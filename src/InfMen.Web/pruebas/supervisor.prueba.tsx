import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test } from 'vitest';
import { App } from '../src/App';
import type { Movimiento, Reporte, ReporteDeEmpresa, ReporteResumen, Rol, Tablero as DatosDelMes } from '../src/tipos';
import { avance, CATALOGO, cifras, entrarComo, estando, LUIS, meses, Rechazo, reporte, servidor, suma, tablero } from './servidor';

const API = { 'GET reportes': tablero(), 'GET reportes?mes=2026-11': tablero(), 'GET reportes/examenes?hasta=2026-11': meses([null, 151, 163, 158, 172, 122]), 'GET reportes/3': reporte(), 'GET catalogo': CATALOGO };
const boton = (nombre: string | RegExp) => screen.getByRole('button', { name: nombre });
const empresa = (nombre: string | RegExp) => screen.findByRole('button', { name: nombre });

describe('el mes, orden por orden', () => {
  beforeEach(() => { location.hash = '/mes/2026-11'; });

  test('dice cuántas esperan su revisión y cómo va cada orden', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    render(<App />);
    expect(await screen.findByRole('heading', { name: '1 orden espera tu revisión' })).toBeVisible();
    expect(screen.getAllByRole('listitem').map((li) => li.textContent)).toEqual(['Minera Ejemplo S.A.C.Orden OS-15Por revisar', 'Pesquera Bahía AzulOrden OS-20Espera a 2 médicos', 'Textiles del CentroOrden OS-30Cerrada', 'Servicios LimaSin orden']);
    expect(screen.getByText('1', { selector: '.numero' })).toHaveTextContent('1/3');
    expect(screen.queryByRole('button', { name: /^Abrir/ })).toBeNull();
  });

  test('dos órdenes de una empresa van por separado, y se abre solo la que se toca', async () => {
    entrarComo('Supervisor');
    const [minera] = tablero().reportes;
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ reportes: [minera!, { ...minera!, id: 6, ordenNumero: 'OS-16', estado: 'Abierto', entregas: [avance(), { ...LUIS, estado: 'Borrador' }] }] }) });
    render(<App />);
    await userEvent.click(await empresa(/OS-15/));
    expect(screen.getAllByRole('button', { name: /Minera/ }).map((b) => [b.textContent, b.getAttribute('aria-expanded')])).toEqual([
      ['Minera Ejemplo S.A.C.Orden OS-15Por revisar', 'true'], ['Minera Ejemplo S.A.C.Orden OS-16Espera a un médico', 'false'],
    ]);
  });

  test('se puede abrir el mes aunque a otra empresa le falte su orden', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ sinReporte: [{ id: 8, razonSocial: 'Agrícola Norte', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }, { id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    render(<App />);
    expect(await empresa('Abrir noviembre')).toBeVisible();
  });

  test('una orden sin titular lo dice, lleva a la ficha y no ofrece abrir el mes', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: 'OS-40', falta: 'Titular', motivo: 'Falta elegir a su médico titular.' }] }) });
    render(<App />);
    await userEvent.click(await empresa(/Servicios Lima/));
    expect(boton(/Servicios Lima/)).toHaveTextContent('Servicios LimaOrden OS-40Sin titular');
    expect(screen.getByText('Falta elegir a su médico titular.')).toBeVisible();
    expect(screen.getByRole('link', { name: 'Ver la ficha de la empresa' })).toHaveAttribute('href', '#/empresas/9');
    expect(screen.queryByRole('button', { name: /^Abrir/ })).toBeNull();
  });

  test('una empresa sin orden explica por qué no tiene reporte', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ reportes: [], sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    render(<App />);
    await userEvent.click(await empresa(/Servicios Lima/));
    expect(screen.getByText('No tiene orden de servicio en ese mes.')).toBeVisible();
    expect(screen.getByRole('heading', { name: 'No queda nada por revisar' })).toBeVisible();
  });

  test('abre el mes para las empresas que faltan', async () => {
    entrarComo('Supervisor');
    const pedidos = servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ reportes: [], sinReporte: [{ id: 1, razonSocial: 'Minera', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }), 'POST reportes/abrir': tablero() });
    render(<App />);
    await userEvent.click(await empresa('Abrir noviembre'));
    expect(await empresa(/Minera Ejemplo/)).toBeVisible();
    expect(pedidos).toEqual([['POST reportes/abrir', { mes: '2026-11' }]]);
  });

  test('si no se puede abrir el mes, dice por qué', async () => {
    entrarComo('Supervisor');
    const [enRevision] = tablero().reportes;
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ reportes: [enRevision!, { ...enRevision!, id: 8, empresa: { id: 8, razonSocial: 'Agrícola Norte' } }], sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }), 'POST reportes/abrir': new Rechazo(400, 'Ese mes todavía no termina.') });
    render(<App />);
    expect(await screen.findByRole('heading', { name: '2 órdenes esperan tu revisión' })).toBeVisible();
    expect(screen.getByText('0', { selector: '.numero' })).toHaveTextContent('0/3');
    expect(screen.queryByText(/aparecerá aquí/)).toBeNull();
    expect(screen.queryByRole('link', { name: 'Agregar la primera empresa' })).toBeNull();
    expect(screen.queryByRole('alert')).toBeNull();
    await userEvent.click(boton('Abrir noviembre'));
    expect(await screen.findByRole('alert')).toHaveTextContent('Ese mes todavía no termina.');
  });

  test('solo se devuelve lo que ya se envió', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes/3': reporte({ entregas: [avance(), { ...LUIS, estado: 'Borrador' }, avance({ id: 9, medico: { id: 22, nombre: 'Rosa Quispe', activo: true }, estado: 'Retirada' })] }) });
    render(<App />);
    await userEvent.click(await empresa(/Minera/));
    expect((await screen.findAllByRole('button', { name: /^(Devolver|Volver a incluir)/ })).map((b) => b.getAttribute('aria-label'))).toEqual(['Devolver a Ana Ruiz']);
  });

  test('recién instalado, sin empresas, dice qué falta', async () => {
    entrarComo('Administrador');
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ reportes: [], sinReporte: [] }) });
    render(<App />);
    expect(await screen.findByRole('heading', { name: 'Todavía no hay empresas' })).toBeVisible();
    expect(screen.getByText(/aparecerá aquí/)).toBeVisible();
  });

  test('al elegir una empresa muestra a sus médicos, y al volver a tocarla se cierra', async () => {
    entrarComo('Supervisor');
    servidor(API);
    render(<App />);
    await userEvent.click(await empresa(/Minera/));
    expect(await empresa(/Minera/)).toHaveAttribute('aria-expanded', 'true');
    expect(await screen.findAllByText('Enviada el 3 de diciembre, 14:10')).toHaveLength(2);
    expect(screen.getByRole('link', { name: 'Ver el reporte completo' })).toHaveAttribute('href', '#/reporte/3');
    await userEvent.click(await empresa(/Minera/));
    expect(screen.queryByRole('link', { name: 'Ver el reporte completo' })).toBeNull();
  });

  test('devuelve una entrega con un motivo', async () => {
    entrarComo('Supervisor');
    const pedidos = servidor({ ...API, 'POST reportes/3/entregas/8/devolver': reporte({ estado: 'Abierto', entregas: [avance(), { ...LUIS, estado: 'Devuelta', observacion: 'Revisa los aptos' }] }) });
    render(<App />);
    await userEvent.click(await empresa(/Minera/));
    await userEvent.click(await screen.findByRole('button', { name: 'Devolver a Luis Soto' }));
    const motivo = screen.getByRole('textbox', { name: '¿Qué debe corregir Luis Soto?' });
    expect(motivo).toHaveFocus();
    await userEvent.type(motivo, 'Revisa los aptos');
    await userEvent.click(boton('Devolver'));
    expect(await screen.findByText('Devuelta: «Revisa los aptos». Lleva 2 de 3.')).toBeVisible();
    expect(pedidos).toEqual([['POST reportes/3/entregas/8/devolver', { motivo: 'Revisa los aptos' }]]);
    expect(screen.queryByRole('textbox')).toBeNull();
    expect(screen.queryByRole('button', { name: 'Cerrar el reporte' })).toBeNull();
  });

  test('cierra, y la lista se pone al día', async () => {
    entrarComo('Supervisor');
    let cerrado = false;
    const [minera, ...demas] = tablero().reportes;
    servidor({
      ...API, 'GET reportes?mes=2026-11': () => tablero({ reportes: [{ ...minera!, estado: cerrado ? 'Cerrado' : 'EnRevision' }, ...demas] }),
      'POST reportes/3/cerrar': () => { cerrado = true; return reporte({ estado: 'Cerrado', cerradoPor: 'Carla Mendoza', cerradoEl: '2026-12-04T15:00:00Z' }); },
    });
    render(<App />);
    await userEvent.click(await empresa(/Minera/));
    await userEvent.click(await screen.findByRole('button', { name: 'Cerrar el reporte' }));
    expect(await screen.findByText('Lo cerró Carla Mendoza el 4 de diciembre, 10:00.')).toBeVisible();
    expect(await screen.findByRole('heading', { name: 'No queda nada por revisar' })).toBeVisible();
    expect(boton('Reabrir')).toBeVisible();
  });

  test('si algo no se puede, dice por qué y sigue ahí', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'POST reportes/3/cerrar': new Rechazo(409, 'Otra persona cambió estos datos.') });
    render(<App />);
    await userEvent.click(await empresa(/Minera/));
    await userEvent.click(await screen.findByRole('button', { name: 'Cerrar el reporte' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona cambió estos datos.');
    expect(boton('Cerrar el reporte')).toBeEnabled();
  });

  test('cambia de mes, hacia atrás y hasta el actual, pero no más allá', async () => {
    estando('2026-12-18T15:00:00Z');
    entrarComo('Supervisor');
    const vacio = (mes: string) => ({ [`GET reportes?mes=${mes}`]: tablero({ mes, reportes: [] }), [`GET reportes/examenes?hasta=${mes}`]: [] });
    servidor({ ...API, ...vacio('2026-10'), ...vacio('2026-12') });
    render(<App />);
    await userEvent.click(await screen.findByRole('link', { name: 'Ver octubre' }));
    expect(await screen.findByText('octubre de 2026')).toBeVisible();
    expect(location.hash).toBe('#/mes/2026-10');
    await waitFor(() => expect(screen.queryByText('122 en noviembre')).toBeNull());
    await userEvent.click(screen.getByRole('link', { name: 'Ver noviembre' }));
    await userEvent.click(await screen.findByRole('link', { name: 'Ver diciembre' }));
    expect(await screen.findByText('diciembre de 2026')).toBeVisible();
    expect(screen.getByRole('link', { name: 'Ver noviembre' })).toBeVisible();
    expect(screen.queryByRole('link', { name: 'Ver enero' })).toBeNull();
  });

  test('el gráfico dice el último mes y el que se toque; un mes sin datos no es cero', async () => {
    entrarComo('Supervisor');
    servidor(API);
    render(<App />);
    expect(await screen.findByText('122 en noviembre')).toBeVisible();
    await userEvent.click(boton('163 exámenes en agosto'));
    expect(screen.getByText('163 en agosto')).toBeVisible();
    await userEvent.click(boton('Sin datos en junio'));
    expect(screen.getByText('Sin datos en junio')).toBeVisible();
  });

  test('administración decide igual que supervisión', async () => {
    entrarComo('Administrador');
    const pedidos = servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }), 'POST reportes/abrir': tablero(), 'POST reportes/3/cerrar': reporte({ estado: 'Cerrado' }) });
    render(<App />);
    expect(await screen.findByRole('heading', { name: '1 orden espera tu revisión' })).toBeVisible();
    await userEvent.click(await empresa('Abrir noviembre'));
    await userEvent.click(await empresa(/Minera/));
    expect(await screen.findByRole('button', { name: 'Devolver a Ana Ruiz' })).toBeVisible();
    await userEvent.click(boton('Cerrar el reporte'));
    await waitFor(() => expect(pedidos.map(([ruta]) => ruta)).toEqual(['POST reportes/abrir', 'POST reportes/3/cerrar']));
  });
});

test('en el mes por orden, cada renglón dice qué falta, y el anillo señala el que se abre', async () => {
  entrarComo('Supervisor');
  location.hash = '/mes/2026-11';
  const falta = { id: 9, razonSocial: 'Servicios Lima' };
  const uno = { ...tablero().reportes[1]!, entregas: [avance({ estado: 'Borrador' })] };
  servidor({ ...API, 'GET reportes?mes=2026-11': tablero({ reportes: [tablero().reportes[0]!, uno], sinReporte: [{ ...falta, ordenNumero: 'OS-40', falta: 'Titular', motivo: 'Elige a su titular.' }, { ...falta, ordenNumero: 'OS-41', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }) });
  render(<App />);
  await userEvent.click(await empresa(/OS-20/));
  expect(screen.getAllByRole('button', { name: /Orden OS/ }).map((b) => b.textContent)).toEqual([
    'Minera Ejemplo S.A.C.Orden OS-15Por revisar', 'Pesquera Bahía AzulOrden OS-20Espera a un médico', 'Servicios LimaOrden OS-40Sin titular', 'Servicios LimaOrden OS-41Falta abrir',
  ]);
  expect([...document.querySelectorAll('.anillo g')].map((g) => [g.textContent, g.querySelector('path')?.getAttribute('class'), g.classList.contains('esta')])).toEqual([
    ['ME', 'tramo ambar', false], ['PB', 'tramo espera', true], ['SL', 'tramo apagado', false], ['SL', 'tramo apagado', false],
  ]);
  await userEvent.click(document.querySelector('.anillo g')!);
  expect(document.querySelector('.anillo .esta')?.textContent).toBe('ME');
});

describe('al entrar: todas las empresas', () => {
  const [minera, pesquera, textiles] = tablero().reportes as [ReporteResumen, ReporteResumen, ReporteResumen];
  const otraOrden = (cambios: Partial<ReporteResumen>): ReporteResumen => ({ ...minera, id: 6, ordenNumero: 'OS-16', examenes: 10, ...cambios });
  const sinOrden = { id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden' as const, motivo: 'No tiene orden de servicio en ese mes.' };
  const abrir = async (datos: Partial<DatosDelMes> = {}, rutas = {}, rol: Rol = 'Supervisor') => {
    entrarComo(rol);
    const pedidos = servidor({ ...API, 'GET reportes': tablero(datos), ...rutas });
    render(<App />);
    await screen.findByRole('heading', { level: 1 });
    return pedidos;
  };
  const filas = () => screen.getAllByRole('listitem').map((li) => [within(li).getByRole('link').getAttribute('href'), li.textContent]);
  const centro = () => document.querySelector('.anillo-centro')?.textContent;

  test('suma los exámenes de todas y ordena las empresas por los que hicieron', async () => {
    await abrir({ reportes: [pesquera, textiles, minera, otraOrden({})], sinReporte: [sinOrden] });
    expect(screen.getByRole('heading', { level: 1, name: 'Todas las empresas' })).toBeVisible();
    expect(centro()).toBe('40exámenes médicos');
    expect(filas()).toEqual([
      ['#/empresa/1/2026-11', 'Minera Ejemplo S.A.C.2 órdenes, 2 por revisar35 exámenes'], ['#/empresa/3/2026-11', 'Textiles del Centro1 orden, cerrada15 exámenes'],
      ['#/empresa/2/2026-11', 'Pesquera Bahía Azul1 orden— exámenes'], ['#/empresa/9/2026-11', 'Servicios LimaSin orden este mes'],
    ]);
    expect(await screen.findByText('122 en noviembre')).toBeVisible();
  });

  test.each<[string, ReporteResumen[], string[], string]>([
    ['todo cerrado', [{ ...minera, estado: 'Cerrado' }, otraOrden({ estado: 'Cerrado' })], [], '2 órdenes, cerradas'],
    ['una cerrada y otra esperando', [{ ...minera, estado: 'Cerrado' }, otraOrden({ estado: 'Abierto' })], [], '2 órdenes'],
    ['una cerrada y otra sin abrir', [{ ...minera, estado: 'Cerrado' }], ['OS-17'], '2 órdenes, 1 sin reporte'],
    ['todas sin abrir', [], ['OS-17', 'OS-18'], '2 órdenes, 2 sin reporte'],
  ])('una empresa con %s lo dice', async (_, reportes, porAbrir, nota) => {
    await abrir({ reportes, sinReporte: porAbrir.map((ordenNumero) => ({ ...minera.empresa, ordenNumero, falta: 'Titular', motivo: 'Falta elegir a su médico titular.' })) });
    expect(screen.getByRole('listitem')).toHaveTextContent(`Minera Ejemplo S.A.C.${nota}`);
    expect(screen.getByText(nota, { selector: 'small' })).toBeVisible();
  });

  test('muestra las cifras del mes junto a las del anterior; lo que nadie llenó no es cero', async () => {
    await abrir({ cifras: cifras({ examenes: 1 }) });
    const cifra = (nombre: string) => screen.getByText(nombre, { selector: 'dt' }).parentElement?.textContent;
    expect(cifra('Trabajadores')).toBe('Trabajadores1,258En octubre, 1,200');
    expect(cifra('Días de descanso médico')).toBe('Días de descanso médico19Sin datos en octubre');
    expect(cifra('Exámenes de retiro hechos')).toBe('Exámenes de retiro hechos3 de 4En octubre, 2 de 4');
    expect(centro()).toBe('1examen médico');
  });

  test('un mes en que nadie llenó nada queda vacío', async () => {
    const nada = cifras({ trabajadores: null, examenes: null, diasDeDescanso: null, retirosHechos: null, retirosProgramados: null });
    await abrir({ reportes: [pesquera], cifras: nada, anterior: nada });
    expect(centro()).toBe('—exámenes médicos');
    expect(screen.getByText('Exámenes de retiro hechos').parentElement).toHaveTextContent('Exámenes de retiro hechos—Sin datos en octubre');
    expect(document.querySelectorAll('.anillo circle')).toHaveLength(1);
  });

  test('al pasar por una empresa, el anillo dice cuánto es suyo', async () => {
    await abrir();
    const textil = screen.getByRole('link', { name: /Textiles/ });
    expect(document.querySelectorAll('.anillo .esta')).toHaveLength(0);
    await userEvent.hover(textil);
    expect(centro()).toBe('15Textiles del Centro');
    expect([...document.querySelectorAll('.anillo .esta')].map((g) => g.textContent)).toEqual(['TC']);
    await userEvent.unhover(textil);
    expect(centro()).toBe('40exámenes médicos');
    textil.focus();
    await waitFor(() => expect(centro()).toBe('15Textiles del Centro'));
    textil.blur();
    await waitFor(() => expect(centro()).toBe('40exámenes médicos'));
  });

  test('cada tramo del anillo mide lo que hizo su empresa, y lleva a su reporte', async () => {
    await abrir({}, { 'GET reportes/empresa/3?mes=2026-11': suma({ empresa: textiles.empresa }) });
    const tramos = () => [...document.querySelectorAll('.anillo g')];
    expect(tramos().map((g) => g.textContent)).toEqual(['ME', 'TC']);
    await userEvent.hover(tramos()[1]!);
    expect(centro()).toBe('15Textiles del Centro');
    await userEvent.unhover(tramos()[1]!);
    expect(centro()).toBe('40exámenes médicos');
    await userEvent.click(tramos()[1]!);
    expect(await screen.findByRole('heading', { level: 1, name: 'Textiles del Centro' })).toBeVisible();
    expect(location.hash).toBe('#/empresa/3/2026-11');
  });

  test('se cambia de una vista a la otra, y al mover el mes se conserva', async () => {
    await abrir({}, { 'GET reportes?mes=2026-10': tablero({ mes: '2026-10', reportes: [] }), 'GET reportes/examenes?hasta=2026-10': [] });
    const actual = () => within(screen.getByRole('navigation', { name: 'Cómo verlo' })).getByRole('link', { current: 'page' });
    expect(actual()).toHaveTextContent('Por empresa');
    await userEvent.click(screen.getByRole('link', { name: 'Por orden' }));
    expect(await screen.findByRole('heading', { name: '1 orden espera tu revisión' })).toBeVisible();
    expect(location.hash).toBe('#/mes/2026-11');
    expect(actual()).toHaveTextContent('Por orden');
    await userEvent.click(screen.getByRole('link', { name: 'Por empresa' }));
    await userEvent.click(await screen.findByRole('link', { name: 'Ver octubre' }));
    expect(await screen.findByText('octubre de 2026')).toBeVisible();
    expect(location.hash).toBe('#/mes/2026-10/empresas');
    expect(actual()).toHaveTextContent('Por empresa');
  });

  test('abre el mes para las órdenes que faltan', async () => {
    const pedidos = await abrir({ reportes: [], sinReporte: [{ ...sinOrden, ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }, { 'POST reportes/abrir': tablero() });
    await userEvent.click(boton('Abrir noviembre'));
    expect(await screen.findByRole('link', { name: /Minera Ejemplo/ })).toBeVisible();
    expect(pedidos).toEqual([['POST reportes/abrir', { mes: '2026-11' }]]);
    expect(screen.queryByRole('button', { name: /^Abrir/ })).toBeNull();
  });

  test('recién instalado, sin empresas, dice qué falta', async () => {
    await abrir({ reportes: [], sinReporte: [] }, {}, 'Administrador');
    expect(screen.getByRole('heading', { name: 'Todavía no hay empresas' })).toBeVisible();
    expect(screen.getByRole('link', { name: 'Agregar la primera empresa' })).toHaveAttribute('href', '#/empresas/nueva');
    expect(screen.queryByText('Trabajadores')).toBeNull();
    expect(screen.queryByText('Elige una empresa para ver su reporte')).toBeNull();
  });

  test('cada barra mide frente a la que más hizo; la que no hizo ninguno va antes de la que no tiene datos', async () => {
    await abrir({ reportes: [pesquera, { ...textiles, examenes: 0 }, minera, otraOrden({ id: 8, empresa: { id: 5, razonSocial: 'Agrícola Sur' } })] });
    expect(screen.getAllByRole('listitem').map((li) => [li.querySelector('strong')?.textContent, li.querySelector<HTMLElement>('.medida-luz')?.style.width])).toEqual([
      ['Minera Ejemplo S.A.C.', '100%'], ['Agrícola Sur', '40%'], ['Textiles del Centro', '0%'], ['Pesquera Bahía Azul', '0%'],
    ]);
  });

  test('a cada empresa se le cuentan solo sus órdenes', async () => {
    const falta = { ordenNumero: 'OS-50', falta: 'Titular' as const, motivo: 'Falta elegir a su médico titular.' };
    await abrir({ reportes: [minera], sinReporte: [{ ...textiles.empresa, ...falta }, { ...pesquera.empresa, ...falta }] });
    expect(screen.getAllByText(/orden/, { selector: 'small' }).map((s) => s.textContent)).toEqual(['1 orden, 1 por revisar', '1 orden, 1 sin reporte', '1 orden, 1 sin reporte']);
  });
});

describe('el reporte de una empresa', () => {
  const BASE = 'GET reportes/empresa/1?mes=2026-11';
  /** La empresa al sumar solo esas órdenes. */
  const con = (elegidas: number[], cambios: Partial<ReporteDeEmpresa> = {}) => {
    const ordenes = suma().ordenes.map((o) => ({ ...o, elegida: elegidas.includes(o.id) }));
    const dentro = (reporteId: number) => ordenes.some((o) => o.elegida && o.reporteId === reporteId);
    return suma({ ordenes, indicadores: suma().indicadores.map((l) => ({ ...l, partes: l.partes.filter((p) => dentro(p.reporteId)) })), ...cambios });
  };
  const abrir = async (rutas: Record<string, unknown> = { [BASE]: suma() }, direccion = '/empresa/1/2026-11') => {
    entrarComo('Supervisor');
    location.hash = direccion;
    servidor({ ...API, ...rutas });
    render(<App />);
    await screen.findByRole('heading', { level: 1 });
  };
  const filas = () => screen.getAllByRole('row').map((r) => [...r.children].map((c) => c.textContent));
  const puestas = () => screen.getAllByRole('button', { pressed: true }).map((b) => b.querySelector('strong')?.textContent);
  const centro = () => document.querySelector('.anillo-centro')?.textContent;

  test('empieza sumando todas sus órdenes, y dice cómo va cada una', async () => {
    await abrir();
    expect(screen.getByRole('heading', { level: 1, name: 'Minera Ejemplo S.A.C.' })).toBeVisible();
    expect(within(screen.getByRole('group', { name: 'Órdenes que suma el reporte' })).getAllByRole('button').map((b) => b.textContent)).toEqual(['Todas3 órdenes', 'OS-15Cerrada', 'OS-16Faltan entregas', 'OS-17Por revisar']);
    expect(puestas()).toEqual(['Todas']);
    expect(screen.getByText('Suma de sus 3 órdenes. Elige una o varias para ver solo esas.')).toBeVisible();
    expect(centro()).toBe('40exámenes médicos');
    expect(screen.getByText('40 en noviembre')).toBeVisible();
    expect(screen.queryByText(/sin luz/)).toBeNull();
    expect(screen.getByText(/^Suma de sus 3 órdenes/).parentElement?.children).toHaveLength(2);
    expect(screen.getByText(/^Suma de sus 3 órdenes/).parentElement).toHaveTextContent(/Faltan entregas en OS-16: sus números pueden cambiar.$/);
    expect(screen.getByRole('link', { name: 'Ver octubre' })).toHaveAttribute('href', '#/empresa/1/2026-10');
    expect(screen.getByRole('link', { name: 'Volver a todas las empresas' })).toHaveAttribute('href', '#/mes/2026-11/empresas');
    expect(screen.getByRole('link', { name: 'Ver la ficha de la empresa' })).toHaveAttribute('href', '#/empresas/1');
  });

  test('se elige una orden, se le suma otra, y al quitar la última vuelven todas', async () => {
    await abrir({
      [BASE]: suma(), [`${BASE}&ordenes=61`]: con([61], { cifras: cifras({ examenes: 10 }), meses: meses([null, 20, 22, 21, 30, 40], [null, 0, 2, 1, 5, 10]) }),
      [`${BASE}&ordenes=61&ordenes=62`]: con([61, 62], { cifras: cifras({ examenes: 15 }) }), [`${BASE}&ordenes=62`]: con([62], { cifras: cifras({ examenes: 5 }) }),
    });
    await userEvent.click(boton(/OS-16/));
    expect(await screen.findByText('Solo OS-16. Quedan fuera OS-15 y OS-17.')).toBeVisible();
    expect(puestas()).toEqual(['OS-16']);
    expect(location.hash).toBe('#/empresa/1/2026-11/61');
    expect(centro()).toBe('10exámenes médicos');
    expect(screen.getByText('10 de 40 en noviembre')).toBeVisible();
    expect(boton('1 de 21 exámenes en setiembre')).toBeVisible();
    expect(screen.getByText('Lo que está sin luz es de las órdenes que no elegiste.')).toBeVisible();
    expect(screen.getByRole('link', { name: 'Ver el reporte de la orden OS-16' })).toHaveAttribute('href', '#/reporte/6');

    await userEvent.click(boton(/OS-17/));
    expect(await screen.findByText('Suma de OS-16 y OS-17. Queda fuera OS-15.')).toBeVisible();
    expect(puestas()).toEqual(['OS-16', 'OS-17']);
    await userEvent.click(boton(/OS-16/));
    expect(await screen.findByText(/^Solo OS-17/)).toBeVisible();
    await userEvent.click(boton(/OS-17/));
    expect(await screen.findByText(/^Suma de sus 3 órdenes/)).toBeVisible();
    expect(puestas()).toEqual(['Todas']);
    expect(location.hash).toBe('#/empresa/1/2026-11');
  });

  test('si la dirección trae todas, es lo mismo que «Todas», y desde ahí se elige una sola', async () => {
    await abrir({ [`${BASE}&ordenes=60&ordenes=61&ordenes=62`]: suma(), [`${BASE}&ordenes=61`]: con([61]) }, '/empresa/1/2026-11/60,61,62');
    expect(puestas()).toEqual(['Todas']);
    await userEvent.click(boton(/OS-16/));
    expect(await screen.findByText(/^Solo OS-16/)).toBeVisible();
    expect(location.hash).toBe('#/empresa/1/2026-11/61');
  });

  test('lo elegido lleva una marca, y lo que espera revisión resalta', async () => {
    await abrir({ [`${BASE}&ordenes=60`]: con([60]) }, '/empresa/1/2026-11/60');
    const pastillas = within(screen.getByRole('group', { name: 'Órdenes que suma el reporte' })).getAllByRole('button');
    expect(pastillas.filter((b) => b.querySelector('svg')).map((b) => b.textContent)).toEqual(['OS-15Cerrada']);
    expect(pastillas.filter((b) => b.querySelector('.atento')).map((b) => b.textContent)).toEqual(['OS-17Por revisar']);
  });

  test('en el anillo, una orden se nombra por lo último de su número', async () => {
    await abrir({ [BASE]: suma({ ordenes: suma().ordenes.map((o, i) => ({ ...o, numero: ['OS-2026-014', '2026123456', 'OS'][i]! })) }) });
    expect([...document.querySelectorAll('.anillo g')].map((g) => g.textContent)).toEqual(['014', '3456', 'OS']);
  });

  test('elegir todas una por una es lo mismo que «Todas», y «Todas» limpia lo elegido', async () => {
    await abrir({ [BASE]: suma(), [`${BASE}&ordenes=60&ordenes=61`]: con([60, 61]) }, '/empresa/1/2026-11/60,61');
    expect(puestas()).toEqual(['OS-15', 'OS-16']);
    await userEvent.click(boton(/OS-17/));
    expect(await screen.findByText(/^Suma de sus 3 órdenes/)).toBeVisible();
    expect(puestas()).toEqual(['Todas']);
    location.hash = '/empresa/1/2026-11/60,61';
    expect(await screen.findByText('Suma de OS-15 y OS-16. Queda fuera OS-17.')).toBeVisible();
    await userEvent.click(boton(/^Todas/));
    expect(await screen.findByText(/^Suma de sus 3 órdenes/)).toBeVisible();
    expect(location.hash).toBe('#/empresa/1/2026-11');
  });

  test('dos toques seguidos valen los dos, aunque el sistema tarde', async () => {
    let soltar = () => {};
    const tarda = new Promise<void>((listo) => { soltar = listo; });
    await abrir({ [BASE]: suma(), [`${BASE}&ordenes=60`]: async () => { await tarda; return con([60]); }, [`${BASE}&ordenes=60&ordenes=62`]: con([60, 62]) });
    await userEvent.click(boton(/OS-15/));
    await waitFor(() => expect(puestas()).toEqual(['OS-15']));
    await userEvent.click(boton(/OS-17/));
    expect(await screen.findByText(/^Suma de OS-15 y OS-17/)).toBeVisible();
    soltar();
    await waitFor(() => expect(puestas()).toEqual(['OS-15', 'OS-17']));
    expect(screen.getByText(/^Suma de OS-15 y OS-17/)).toBeVisible();
  });

  test('los tramos del anillo miden lo de cada orden, y también la eligen', async () => {
    await abrir({ [BASE]: suma(), [`${BASE}&ordenes=62`]: con([62]) });
    const tramos = () => [...document.querySelectorAll('.anillo g')];
    expect(document.querySelectorAll('.anillo .esta')).toHaveLength(0);
    expect(tramos().map((g) => [g.textContent, g.querySelector('path')?.getAttribute('class')])).toEqual([['15', 'tramo hielo'], ['16', 'tramo hielo'], ['17', 'tramo hielo']]);
    await userEvent.click(tramos()[2]!);
    expect(await screen.findByText(/^Solo OS-17/)).toBeVisible();
    expect(tramos().map((g) => g.querySelector('path')?.getAttribute('class'))).toEqual(['tramo espera', 'tramo espera', 'tramo hielo']);
    expect([...document.querySelectorAll('.anillo .esta')].map((g) => g.textContent)).toEqual(['17']);
  });

  test('al cambiar de mes se conservan las órdenes elegidas', async () => {
    await abrir({ [`${BASE}&ordenes=60`]: con([60]), 'GET reportes/empresa/1?mes=2026-10&ordenes=60': con([60], { mes: '2026-10' }) }, '/empresa/1/2026-11/60');
    await userEvent.click(screen.getByRole('link', { name: 'Ver octubre' }));
    expect(await screen.findByText('octubre de 2026')).toBeVisible();
    expect(location.hash).toBe('#/empresa/1/2026-10/60');
    expect(puestas()).toEqual(['OS-15']);
  });

  test('la tabla tiene una columna por orden elegida, que lleva a su reporte, y cambia de sección', async () => {
    await abrir();
    expect(screen.getByRole('heading', { name: 'Los 4 indicadores' })).toBeVisible();
    expect(filas()).toEqual([['Indicador', 'OS-15', 'OS-16', 'OS-17', 'Total'], ['Cesados', '25', '—', '—', '25'], ['Programados', '—', '—', '—', '—']]);
    expect(screen.getByRole('link', { name: 'Ver el reporte de la orden OS-17' })).toHaveAttribute('href', '#/reporte/7');
    const seccion = screen.getByRole('combobox', { name: 'Sección' });
    expect(within(seccion).getAllByRole('option').map((o) => o.textContent)).toEqual(['Datos generales', 'Exámenes médicos', 'Capacitaciones']);
    await userEvent.selectOptions(seccion, 'Datos generales');
    expect(filas().slice(1)).toEqual([['Total de trabajadores', '1,208', '50', '—', '1,258']]);
  });

  test('con una sola orden elegida no repite el total', async () => {
    await abrir({ [`${BASE}&ordenes=60`]: con([60]) }, '/empresa/1/2026-11/60');
    expect(filas()[0]).toEqual(['Indicador', 'OS-15']);
    expect(filas()[1]).toEqual(['Cesados', '25']);
  });

  test('una sección que ese mes no se llenaba no aparece', async () => {
    await abrir({ [BASE]: suma({ indicadores: suma().indicadores.filter((l) => !l.codigo.startsWith('1.')) }) });
    expect(screen.getAllByRole('option').map((o) => o.textContent)).toEqual(['Datos generales', 'Capacitaciones']);
    expect(filas()[1]?.[0]).toBe('Total de trabajadores');
  });

  test('dice cómo salieron los exámenes, con palabras y no solo con colores', async () => {
    await abrir();
    const tipo = (nombre: string) => screen.getByText(nombre).closest('.resultado');
    expect(tipo('Preocupacionales')).toHaveTextContent(/^Preocupacionales2420 aptos3 con restricción1 no apto$/);
    expect(tipo('Anuales')).toHaveTextContent(/^AnualesSin datos$/);
    expect(tipo('Anuales')?.querySelector('.reparto')).toBeNull();
  });

  test('las enfermedades crónicas van de la más a la menos frecuente', async () => {
    await abrir();
    const lista = screen.getByRole('heading', { name: 'Enfermedades crónicas' }).parentElement!;
    expect([...lista.querySelectorAll('dl > div')].map((d) => [d.textContent, d.querySelector<HTMLElement>('.medida-luz')?.style.width])).toEqual([
      ['dislipidemia25.0', '100%'], ['sobrepeso20.0', '80%'], ['obesidad4.5', '18%'], ['diabetes—', '0%'],
    ]);
  });

  test('avisa de lo que puede cambiar los números', async () => {
    const [cerrada, abierta, enRevision] = suma().ordenes;
    await abrir({ [BASE]: suma({
      ordenes: [{ ...cerrada!, alCierre: false }, abierta!, { ...enRevision!, estado: 'Abierto', examenes: null }], indicadores: con([60, 61]).indicadores,
      sinReporte: [{ id: 1, razonSocial: 'Minera Ejemplo S.A.C.', ordenNumero: 'OS-18', falta: 'Titular', motivo: 'Falta elegir a su médico titular.' }],
    }) });
    expect(screen.getAllByText(/./, { selector: '.filtro .atento' }).map((a) => a.textContent)).toEqual([
      'Faltan entregas en OS-16: sus números pueden cambiar.', 'Sin datos todavía en OS-17: no suma.',
      'OS-15 terminó antes de fin de mes: lo que se cuenta al cierre, como el total de trabajadores, no se le suma.', 'OS-18: Falta elegir a su médico titular.',
    ]);
  });

  test('con todo cerrado no avisa nada, y las órdenes vacías se avisan juntas', async () => {
    const avisos = () => screen.queryAllByText(/./, { selector: '.filtro .que-suma .atento' }).map((a) => a.textContent);
    const cerradas = suma().ordenes.map((o) => ({ ...o, estado: 'Cerrado' as const }));
    await abrir({ [BASE]: suma({ ordenes: cerradas }), 'GET reportes/empresa/1?mes=2026-10': suma({ mes: '2026-10', ordenes: cerradas, indicadores: con([60]).indicadores }) });
    expect(avisos()).toEqual([]);
    await userEvent.click(screen.getByRole('link', { name: 'Ver octubre' }));
    await screen.findByText('octubre de 2026');
    expect(avisos()).toEqual(['Sin datos todavía en OS-16 y OS-17: no suman.']);
  });

  test('si solo tiene una orden no hay nada que elegir', async () => {
    await abrir({ [BASE]: suma({ ordenes: suma().ordenes.slice(0, 1) }) });
    expect(screen.getByText('Su única orden este mes es OS-15.')).toBeVisible();
    expect(screen.queryByRole('group', { name: 'Órdenes que suma el reporte' })).toBeNull();
    expect(screen.getByRole('link', { name: 'Ver el reporte de la orden OS-15' })).toHaveAttribute('href', '#/reporte/3');
  });

  test('un mes sin reportes lo dice, y se puede seguir a otro mes', async () => {
    const nada = cifras({ trabajadores: null, examenes: null, diasDeDescanso: null, retirosHechos: null, retirosProgramados: null });
    await abrir({ [BASE]: suma({ ordenes: [], indicadores: [], cifras: nada, sinReporte: [{ id: 1, razonSocial: 'Minera Ejemplo S.A.C.', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    expect(screen.getByText('No hay reportes en noviembre de 2026.')).toBeVisible();
    expect(screen.getByText('No tiene orden de servicio en ese mes.')).toBeVisible();
    expect(screen.queryByRole('table')).toBeNull();
    expect(screen.queryByText('Trabajadores')).toBeNull();
    expect(screen.getByRole('link', { name: 'Ver octubre' })).toBeVisible();
  });

  test('si un cambio no llega, no deja a la vista números de otra elección', async () => {
    const rutas: Record<string, unknown> = { [BASE]: suma(), [`${BASE}&ordenes=60`]: new Rechazo(500, '') };
    await abrir(rutas);
    await userEvent.click(boton(/OS-15/));
    expect(await screen.findByRole('alert')).toHaveTextContent('Algo falló');
    expect(screen.queryByRole('table')).toBeNull();
  });

  test('una empresa que no existe, o una dirección mal escrita, lo dice', async () => {
    entrarComo('Supervisor');
    location.hash = '/empresa/99/2026-11/a,b';
    servidor(API);
    render(<App />);
    expect(await screen.findByRole('alert')).toHaveTextContent('No se encontró');
  });
});

describe('llenar por un médico', () => {
  const CUATRO = reporte({ estado: 'Abierto', entregas: [avance(), { ...LUIS, estado: 'Borrador' }, avance({ id: 9, medico: { id: 22, nombre: 'Rosa Quispe', activo: true }, estado: 'Devuelta' }), avance({ id: 10, medico: { id: 23, nombre: 'Berta Díaz', activo: true }, estado: 'Retirada' })] });
  const enlaces = async (rol: Rol, datos: Reporte) => {
    entrarComo(rol);
    location.hash = '/reporte/3';
    servidor({ ...API, 'GET reportes/3': datos });
    render(<App />);
    await screen.findByRole('table');
    return screen.queryAllByRole('link', { name: /^Llenar/ }).map((a) => [a.getAttribute('aria-label'), a.getAttribute('href')]);
  };

  test('administración llega desde el reporte a lo que falta enviar', async () => {
    expect(await enlaces('Administrador', CUATRO)).toEqual([['Llenar por Luis Soto', '#/entrega/8'], ['Llenar por Rosa Quispe', '#/entrega/9']]);
  });

  test('cada renglón dice quién es titular y cuánto lleva', async () => {
    await enlaces('Administrador', reporte({ estado: 'Abierto', entregas: [avance({ estado: 'Borrador', llenos: 0 }), { ...LUIS, estado: 'Borrador' }] }));
    const renglon = (nombre: string) => screen.getByText(nombre, { selector: '.renglon strong' }).parentElement;
    expect(renglon('Ana Ruiz')).toHaveTextContent(/^Ana Ruiz, titularSin empezar\.$/);
    expect(renglon('Luis Soto')).toHaveTextContent(/^Luis SotoLleva 2 de 3\.$/);
    expect(screen.queryByText(/^Lo cerró/)).toBeNull();
  });

  test.each<Rol>(['Supervisor', 'Medico'])('%s no llena por otro', async (rol) => {
    expect(await enlaces(rol, CUATRO)).toEqual([]);
  });
});

describe('el reporte sumado', () => {
  const abrir = async (rol: 'Supervisor' | 'Medico', rutas = {}) => {
    entrarComo(rol);
    location.hash = '/reporte/3';
    const pedidos = servidor({ ...API, ...rutas });
    render(<App />);
    await screen.findByRole('table');
    return pedidos;
  };
  const filas = () => screen.getAllByRole('row').map((r) => [...r.children].map((c) => c.textContent));
  const seccion = (nombre: RegExp) => within(screen.getByRole('navigation', { name: 'Secciones' })).getByRole('button', { name: nombre });

  test('muestra lo que puso cada médico y la suma; lo vacío no es cero', async () => {
    await abrir('Supervisor');
    expect(filas()).toEqual([['Indicador', 'Ana Ruiz', 'Luis Soto', 'Total'], ['Total de trabajadores', '1,208', '—', '1,208']]);
    await userEvent.click(seccion(/Exámenes/));
    expect(filas().slice(1)).toEqual([['Cesados', '10', '15', '25'], ['Programados', '—', '—', '—']]);
    expect(seccion(/Exámenes/)).toHaveTextContent('Falta 1');
    expect(seccion(/Datos generales/)).not.toHaveTextContent('Falta');
    await userEvent.click(seccion(/Capacitaciones/));
    expect(filas()[1]?.[0]).toBe('Otros temasLuis Soto: «Señalización»');
    expect(screen.getByText('66.7 %')).toBeVisible();
    expect(screen.getByText('Total de días').nextSibling).toHaveTextContent(/^—$/);
    expect(screen.getByText('Por revisar, orden OS-15')).toBeVisible();
    expect(screen.getByRole('link', { name: 'Ver el reporte de la empresa' })).toHaveAttribute('href', '#/empresa/1/2026-11');
  });

  test('con un solo médico no repite la columna', async () => {
    await abrir('Supervisor', { 'GET reportes/3': reporte({ entregas: [avance(), { ...LUIS, estado: 'Retirada', observacion: 'De vacaciones' }] }) });
    expect(filas()[0]).toEqual(['Indicador', 'Total']);
    expect(screen.getByText('Fuera de este mes: «De vacaciones»')).toBeVisible();
    expect(boton('Volver a incluir a Luis Soto')).toBeVisible();
  });

  test('retira a un médico ausente o lo nombra titular, pero al titular no lo retira', async () => {
    const pedidos = await abrir('Supervisor', { 'POST reportes/3/entregas/8/retirar': reporte(), 'PUT reportes/3/titular': reporte() });
    expect(screen.queryByRole('button', { name: 'Retirar a Ana Ruiz' })).toBeNull();
    await userEvent.click(boton('Retirar a Luis Soto'));
    await userEvent.type(screen.getByRole('textbox'), 'De vacaciones');
    await userEvent.click(boton('Retirar'));
    await waitFor(() => expect(screen.queryByRole('textbox')).toBeNull());
    await userEvent.click(boton('Hacer titular a Luis Soto'));
    await userEvent.type(screen.getByRole('textbox'), 'Ana viajó');
    await userEvent.click(boton('Hacer titular'));
    await waitFor(() => expect(pedidos).toEqual([['POST reportes/3/entregas/8/retirar', { motivo: 'De vacaciones' }], ['PUT reportes/3/titular', { medicoId: 21, motivo: 'Ana viajó' }]]));
  });

  test('a quien se retiró se le puede volver a incluir', async () => {
    const pedidos = await abrir('Supervisor', { 'GET reportes/3': reporte({ entregas: [avance(), { ...LUIS, estado: 'Retirada' }] }), 'POST reportes/3/entregas/8/devolver': reporte() });
    expect(screen.queryByRole('button', { name: 'Retirar a Ana Ruiz' })).toBeNull();
    await userEvent.click(boton('Volver a incluir a Luis Soto'));
    await userEvent.type(screen.getByRole('textbox', { name: '¿Qué debe hacer Luis Soto ahora?' }), 'Completa noviembre');
    await userEvent.click(boton('Volver a incluir'));
    await waitFor(() => expect(pedidos).toEqual([['POST reportes/3/entregas/8/devolver', { motivo: 'Completa noviembre' }]]));
  });

  test('reabrir pide un motivo, y se puede cancelar', async () => {
    const pedidos = await abrir('Supervisor', { 'GET reportes/3': reporte({ estado: 'Cerrado', cerradoPor: 'Carla', cerradoEl: '2026-12-04T15:00:00Z' }), 'POST reportes/3/reabrir': reporte() });
    expect(screen.queryByRole('button', { name: /Devolver/ })).toBeNull();
    await userEvent.click(boton('Reabrir'));
    await userEvent.click(boton('Cancelar'));
    expect(screen.queryByRole('textbox')).toBeNull();
    await userEvent.click(boton('Reabrir'));
    await userEvent.type(screen.getByRole('textbox', { name: '¿Por qué hay que reabrirlo?' }), 'Faltó un caso{Tab}{Enter}');
    expect(await screen.findByRole('button', { name: 'Cerrar el reporte' })).toBeVisible();
    expect(pedidos).toEqual([['POST reportes/3/reabrir', { motivo: 'Faltó un caso' }]]);
  });

  test('el historial cuenta quién hizo qué, lo más nuevo primero', async () => {
    const base = { medico: null, codigo: null, antes: null, despues: null, motivo: null };
    await abrir('Supervisor', { 'GET reportes/3/historial': [
      { ...base, cuando: '2026-12-01T05:00:00Z', quien: 'Sistema', accion: 'Abierto' },
      { ...base, cuando: '2026-12-03T19:10:00Z', quien: 'Carla', accion: 'Devuelta', medico: 'Ana Ruiz', motivo: 'Revisa' },
      { ...base, cuando: '2026-12-03T20:00:00Z', quien: 'Ana Ruiz', accion: 'ValorCambiado', medico: 'Ana Ruiz', codigo: '1.3.2', antes: null, despues: '4' },
    ] });
    await userEvent.click(boton('Ver el historial'));
    const lista = await screen.findByRole('list', { name: 'Historial' });
    expect(within(lista).getAllByRole('listitem').map((li) => li.textContent)).toEqual([
      '3 de diciembre, 15:00Ana Ruiz cambió «Programados» de vacío a 4', '3 de diciembre, 14:10Carla devolvió la entrega de Ana Ruiz: «Revisa»', '1 de diciembre, 00:00Sistema abrió el mes',
    ]);
  });

  test.each<[Partial<Movimiento>, string]>([
    [{ accion: 'ValorCambiado', medico: 'Carla', codigo: '1.3.1', antes: '4', despues: null }, 'Carla cambió «Cesados» de 4 a vacío'],
    [{ accion: 'ValorCambiado', medico: 'Luis Soto', codigo: '1.3.1', antes: null, despues: '4' }, 'Carla cambió «Cesados» de vacío a 4 en la entrega de Luis Soto'],
    [{ accion: 'Enviada', medico: 'Carla' }, 'Carla envió su entrega'],
    [{ accion: 'Enviada', medico: 'Luis Soto' }, 'Carla envió la entrega de Luis Soto'],
    [{ accion: 'Retirada', medico: 'Luis Soto', motivo: 'Vacaciones' }, 'Carla retiró a Luis Soto: «Vacaciones»'],
    [{ accion: 'TitularCambiado', medico: 'Luis Soto' }, 'Carla nombró titular a Luis Soto'],
    [{ accion: 'Cerrado' }, 'Carla cerró el reporte'],
    [{ accion: 'Reabierto', motivo: 'Faltó un caso' }, 'Carla reabrió el reporte: «Faltó un caso»'],
  ])('el historial cuenta %o', async (movimiento, texto) => {
    await abrir('Supervisor', { 'GET reportes/3/historial': [{ cuando: '2026-12-01T05:00:00Z', quien: 'Carla', medico: null, codigo: null, antes: null, despues: null, motivo: null, ...movimiento }] });
    await userEvent.click(boton('Ver el historial'));
    expect(await screen.findByRole('list', { name: 'Historial' })).toHaveTextContent(`00:00${texto}`);
  });

  test('si el historial no llega, lo dice y se puede pedir otra vez', async () => {
    await abrir('Supervisor', { 'GET reportes/3/historial': new Rechazo(500, '') });
    await userEvent.click(boton('Ver el historial'));
    expect(await screen.findByRole('alert')).toHaveTextContent('Algo falló');
    expect(boton('Ver el historial')).toBeEnabled();
  });

  test('un médico ve la suma, sin acciones ni historial', async () => {
    await abrir('Medico');
    expect(screen.queryByRole('button', { name: /Devolver|Retirar|titular|Cerrar el reporte|historial/ })).toBeNull();
    expect(screen.queryByRole('link', { name: 'Ver el reporte de la empresa' })).toBeNull();
    expect(screen.getByText(/Minera Ejemplo S.A.C., noviembre de 2026/)).toBeVisible();
  });
});

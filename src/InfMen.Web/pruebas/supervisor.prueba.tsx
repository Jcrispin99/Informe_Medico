import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, test } from 'vitest';
import { App } from '../src/App';
import type { Movimiento, Reporte, ReporteResumen, Rol, Tablero as DatosDelMes } from '../src/tipos';
import { avance, CATALOGO, entrarComo, estando, LUIS, Rechazo, reporte, servidor, suma, tablero } from './servidor';

const EXAMENES = [null, 151, 163, 158, 172, 122].map((total, i) => ({ mes: `2026-${String(i + 6).padStart(2, '0')}`, total }));
const API = { 'GET reportes': tablero(), 'GET reportes/examenes?hasta=2026-11': EXAMENES, 'GET reportes/3': reporte(), 'GET catalogo': CATALOGO };
const boton = (nombre: string | RegExp) => screen.getByRole('button', { name: nombre });
const empresa = (nombre: string | RegExp) => screen.findByRole('button', { name: nombre });

describe('el inicio del supervisor', () => {
  test('dice cuántas esperan su revisión y cómo va cada orden', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes': tablero({ sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    render(<App />);
    expect(await screen.findByRole('heading', { name: '1 orden espera tu revisión' })).toBeVisible();
    expect(screen.getAllByRole('listitem').map((li) => li.textContent)).toEqual(['Minera Ejemplo S.A.C.Orden OS-15Por revisar', 'Pesquera Bahía AzulOrden OS-20Espera a 2 médicos', 'Textiles del CentroOrden OS-30Cerrada', 'Servicios LimaSin orden']);
    expect(screen.getByText('1', { selector: '.numero' })).toHaveTextContent('1/3');
    expect(screen.queryByRole('button', { name: /^Abrir/ })).toBeNull();
  });

  test('dos órdenes de una empresa van por separado, y se abre solo la que se toca', async () => {
    entrarComo('Supervisor');
    const [minera] = tablero().reportes;
    servidor({ ...API, 'GET reportes': tablero({ reportes: [minera!, { ...minera!, id: 6, ordenNumero: 'OS-16', estado: 'Abierto', entregas: [avance(), { ...LUIS, estado: 'Borrador' }] }] }) });
    render(<App />);
    await userEvent.click(await empresa(/OS-15/));
    expect(screen.getAllByRole('button', { name: /Minera/ }).map((b) => [b.textContent, b.getAttribute('aria-expanded')])).toEqual([
      ['Minera Ejemplo S.A.C.Orden OS-15Por revisar', 'true'], ['Minera Ejemplo S.A.C.Orden OS-16Espera a un médico', 'false'],
    ]);
  });

  test('se puede abrir el mes aunque a otra empresa le falte su orden', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes': tablero({ sinReporte: [{ id: 8, razonSocial: 'Agrícola Norte', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }, { id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    render(<App />);
    expect(await empresa('Abrir noviembre')).toBeVisible();
  });

  test('una orden sin titular lo dice, lleva a la ficha y no ofrece abrir el mes', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes': tablero({ sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: 'OS-40', falta: 'Titular', motivo: 'Falta elegir a su médico titular.' }] }) });
    render(<App />);
    await userEvent.click(await empresa(/Servicios Lima/));
    expect(boton(/Servicios Lima/)).toHaveTextContent('Servicios LimaOrden OS-40Sin titular');
    expect(screen.getByText('Falta elegir a su médico titular.')).toBeVisible();
    expect(screen.getByRole('link', { name: 'Ver la ficha de la empresa' })).toHaveAttribute('href', '#/empresas/9');
    expect(screen.queryByRole('button', { name: /^Abrir/ })).toBeNull();
  });

  test('una empresa sin orden explica por qué no tiene reporte', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes': tablero({ reportes: [], sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] }) });
    render(<App />);
    await userEvent.click(await empresa(/Servicios Lima/));
    expect(screen.getByText('No tiene orden de servicio en ese mes.')).toBeVisible();
    expect(screen.getByRole('heading', { name: 'No queda nada por revisar' })).toBeVisible();
  });

  test('abre el mes para las empresas que faltan', async () => {
    entrarComo('Supervisor');
    const pedidos = servidor({ ...API, 'GET reportes': tablero({ reportes: [], sinReporte: [{ id: 1, razonSocial: 'Minera', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }), 'POST reportes/abrir': tablero() });
    render(<App />);
    await userEvent.click(await empresa('Abrir noviembre'));
    expect(await empresa(/Minera Ejemplo/)).toBeVisible();
    expect(pedidos).toEqual([['POST reportes/abrir', { mes: '2026-11' }]]);
  });

  test('si no se puede abrir el mes, dice por qué', async () => {
    entrarComo('Supervisor');
    const [enRevision] = tablero().reportes;
    servidor({ ...API, 'GET reportes': tablero({ reportes: [enRevision!, { ...enRevision!, id: 8, empresa: { id: 8, razonSocial: 'Agrícola Norte' } }], sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }), 'POST reportes/abrir': new Rechazo(400, 'Ese mes todavía no termina.') });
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
    servidor({ ...API, 'GET reportes': tablero({ reportes: [], sinReporte: [] }) });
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
      ...API, 'GET reportes': () => tablero({ reportes: [{ ...minera!, estado: cerrado ? 'Cerrado' : 'EnRevision' }, ...demas] }),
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
    servidor({ ...API, ...vacio('2026-10'), ...vacio('2026-12'), 'GET reportes?mes=2026-11': tablero() });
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
    const pedidos = servidor({ ...API, 'GET reportes': tablero({ sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: 'OS-40', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] }), 'POST reportes/abrir': tablero(), 'POST reportes/3/cerrar': reporte({ estado: 'Cerrado' }) });
    render(<App />);
    expect(await screen.findByRole('heading', { name: '1 orden espera tu revisión' })).toBeVisible();
    await userEvent.click(await empresa('Abrir noviembre'));
    await userEvent.click(await empresa(/Minera/));
    expect(await screen.findByRole('button', { name: 'Devolver a Ana Ruiz' })).toBeVisible();
    await userEvent.click(boton('Cerrar el reporte'));
    await waitFor(() => expect(pedidos.map(([ruta]) => ruta)).toEqual(['POST reportes/abrir', 'POST reportes/3/cerrar']));
  });
});

describe('el inicio, por empresa', () => {
  const [minera, pesquera, textiles] = tablero().reportes as [ReporteResumen, ReporteResumen, ReporteResumen];
  const otraOrden = (cambios: Partial<ReporteResumen>): ReporteResumen => ({ ...minera, id: 6, ordenNumero: 'OS-16', ...cambios });
  const abrir = async (datos: Partial<DatosDelMes> = {}, rutas = {}, direccion = '/mes/2026-11/empresas') => {
    entrarComo('Supervisor');
    location.hash = direccion;
    const pedidos = servidor({ ...API, 'GET reportes?mes=2026-11': tablero(datos), ...rutas });
    render(<App />);
    await screen.findByRole('heading', { level: 1 });
    return pedidos;
  };
  const filas = () => screen.getAllByRole('listitem').map((li) => li.textContent);

  test('se cambia de una vista a la otra, y al mover el mes se conserva', async () => {
    entrarComo('Supervisor');
    servidor({ ...API, 'GET reportes?mes=2026-11': tablero(), 'GET reportes?mes=2026-10': tablero({ mes: '2026-10', reportes: [] }), 'GET reportes/examenes?hasta=2026-10': [] });
    render(<App />);
    const actual = () => within(screen.getByRole('navigation', { name: 'Cómo verlo' })).getByRole('link', { current: 'page' });
    expect(await screen.findByRole('heading', { name: '1 orden espera tu revisión' })).toBeVisible();
    expect(actual()).toHaveTextContent('Por orden');
    await userEvent.click(screen.getByRole('link', { name: 'Por empresa' }));
    expect(await screen.findByRole('heading', { name: '1 empresa espera tu revisión' })).toBeVisible();
    expect(actual()).toHaveTextContent('Por empresa');
    await userEvent.click(screen.getByRole('link', { name: 'Ver octubre' }));
    expect(await screen.findByText('octubre de 2026')).toBeVisible();
    expect(location.hash).toBe('#/mes/2026-10/empresas');
    await userEvent.click(screen.getByRole('link', { name: 'Por orden' }));
    expect(location.hash).toBe('#/mes/2026-10');
  });

  test('junta las órdenes de cada empresa y cuenta empresas', async () => {
    await abrir({ reportes: [minera, otraOrden({ estado: 'Cerrado' }), pesquera, textiles, { ...textiles, id: 9, ordenNumero: 'OS-31' }], sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] });
    expect(filas()).toEqual(['Minera Ejemplo S.A.C.2 órdenes1 orden por revisar', 'Pesquera Bahía AzulOrden OS-20Espera a 2 médicos', 'Textiles del Centro2 órdenesCerrada', 'Servicios LimaSin orden']);
    expect(screen.getByText('1', { selector: '.numero' })).toHaveTextContent('1/3');
  });

  test('si esperan varias empresas, dice cuántas', async () => {
    await abrir({ reportes: [minera, otraOrden({}), { ...pesquera, estado: 'EnRevision' }] });
    expect(screen.getByRole('heading', { name: '2 empresas esperan tu revisión' })).toBeVisible();
  });

  test.each(['/mes/2026-11', '/mes/2026-11/empresas'])('en %s se abre solo la empresa que se toca', async (direccion) => {
    const sinOrden = (id: number, razonSocial: string) => ({ id, razonSocial, ordenNumero: null, falta: 'Orden' as const, motivo: 'No tiene orden de servicio en ese mes.' });
    await abrir({ reportes: [], sinReporte: [sinOrden(8, 'Agrícola Norte'), sinOrden(9, 'Servicios Lima')] }, {}, direccion);
    await userEvent.click(boton(/Servicios Lima/));
    expect(screen.getAllByRole('button', { expanded: true }).map((b) => b.textContent)).toEqual(['Servicios LimaSin orden']);
  });

  test.each<[string, ReporteResumen[], string[], string]>([
    ['varias por revisar', [minera, otraOrden({})], [], '2 órdenes por revisar'],
    ['una cerrada y otra esperando', [{ ...minera, estado: 'Cerrado' }, otraOrden({ estado: 'Abierto' })], [], '1 de 2 cerradas'],
    ['una cerrada y otra sin abrir', [{ ...minera, estado: 'Cerrado' }], ['OS-17'], '1 de 2 cerradas'],
  ])('una empresa con %s lo dice', async (_, reportes, porAbrir, texto) => {
    await abrir({ reportes, sinReporte: porAbrir.map((ordenNumero) => ({ ...minera.empresa, ordenNumero, falta: 'Abrir', motivo: 'Falta abrir el mes.' })) });
    expect(filas()).toEqual([`Minera Ejemplo S.A.C.2 órdenes${texto}`]);
  });

  test('al elegir una empresa lista sus órdenes y lleva a cada reporte y a la suma', async () => {
    await abrir({ reportes: [minera], sinReporte: [{ ...minera.empresa, ordenNumero: 'OS-16', falta: 'Abrir', motivo: 'Falta abrir el mes.' }] });
    await userEvent.click(boton(/Minera/));
    expect(screen.getAllByRole('link', { name: /orden|suma/ }).map((a) => [a.getAttribute('aria-label') ?? a.textContent, a.getAttribute('href')]).filter(([, href]) => !href?.startsWith('#/mes'))).toEqual([
      ['Ver el reporte de la orden OS-15', '#/reporte/3'], ['Ver la suma de la empresa', '#/empresa/1/2026-11'],
    ]);
    expect(screen.getByText('Orden OS-16', { selector: 'strong' }).parentElement).toHaveTextContent('Orden OS-16Falta abrir');
    expect(screen.queryByRole('button', { name: /Cerrar el reporte/ })).toBeNull();
  });

  test('una empresa sin orden no tiene qué sumar', async () => {
    await abrir({ reportes: [], sinReporte: [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden', motivo: 'No tiene orden de servicio en ese mes.' }] });
    await userEvent.click(boton(/Servicios Lima/));
    expect(screen.getByText('No tiene orden de servicio en ese mes.')).toBeVisible();
    expect(screen.queryByRole('link', { name: 'Ver la suma de la empresa' })).toBeNull();
  });
});

describe('la suma de una empresa', () => {
  const abrir = async (datos = suma(), rol: Rol = 'Supervisor') => {
    entrarComo(rol);
    location.hash = '/empresa/1/2026-11';
    servidor({ ...API, 'GET reportes/empresa/1?mes=2026-11': datos });
    render(<App />);
  };
  const filas = () => screen.getAllByRole('row').map((r) => [...r.children].map((c) => c.textContent));

  test('muestra lo de cada orden, el total y lo que se calcula con él', async () => {
    await abrir();
    expect(await screen.findByText('Minera Ejemplo S.A.C., noviembre de 2026')).toBeVisible();
    expect(filas()).toEqual([['Indicador', 'Orden OS-15', 'Orden OS-16', 'Total'], ['Total de trabajadores', '1,208', '50', '1,258']]);
    await userEvent.click(within(screen.getByRole('navigation', { name: 'Secciones' })).getByRole('button', { name: /Exámenes/ }));
    expect(filas().slice(1)).toEqual([['Cesados', '25', '—', '25'], ['Programados', '—', '—', '—']]);
    expect(screen.getByText('75 %')).toBeVisible();
    expect(screen.getByText('3', { selector: '.numero' }).nextSibling).toHaveTextContent('de 4 con datos');
    expect(screen.queryByText(/terminó antes/)).toBeNull();
  });

  test('dice cómo va cada orden y lleva a su reporte, donde se decide', async () => {
    await abrir();
    const orden = async (numero: string) => (await screen.findByText(`Orden ${numero}`, { selector: 'strong' })).parentElement;
    expect(await orden('OS-15')).toHaveTextContent('Orden OS-15Cerrado');
    expect(await orden('OS-16')).toHaveTextContent('Orden OS-16Faltan entregas');
    expect(screen.getByRole('link', { name: 'Ver el reporte de la orden OS-16' })).toHaveAttribute('href', '#/reporte/6');
    expect(screen.queryByRole('button', { name: /Cerrar|Devolver|historial/ })).toBeNull();
  });

  test('explica por qué una orden que ya terminó no entra en lo que se cuenta al cierre', async () => {
    const [una, otra] = suma().ordenes;
    await abrir(suma({ ordenes: [{ ...una!, alCierre: false }, otra!] }));
    expect(await screen.findByText('La orden OS-15 terminó antes de fin de mes: lo que se cuenta al cierre, como el total de trabajadores, no se le suma.')).toBeVisible();
  });

  test('con una sola orden no repite la columna', async () => {
    await abrir(suma({ ordenes: suma().ordenes.slice(0, 1) }));
    await screen.findByRole('table');
    expect(filas()[0]).toEqual(['Indicador', 'Total']);
  });

  test('una sección que ese mes no se llenaba no aparece', async () => {
    await abrir(suma({ indicadores: suma().indicadores.filter((l) => l.codigo !== '5.10') }));
    const secciones = within(await screen.findByRole('navigation', { name: 'Secciones' })).getAllByRole('button').map((b) => b.textContent);
    expect(secciones).toEqual([expect.stringContaining('Datos generales'), expect.stringContaining('Exámenes médicos')]);
  });

  test('si no hay reportes ese mes, lo dice', async () => {
    entrarComo('Supervisor');
    location.hash = '/empresa/1/2001-01';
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
    expect(screen.getByRole('link', { name: 'Ver la suma de la empresa' })).toHaveAttribute('href', '#/empresa/1/2026-11');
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
    expect(screen.queryByRole('link', { name: 'Ver la suma de la empresa' })).toBeNull();
    expect(screen.getByText(/Minera Ejemplo S.A.C., noviembre de 2026/)).toBeVisible();
  });
});

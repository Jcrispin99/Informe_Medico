import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test } from 'vitest';
import { App } from '../src/App';
import type { Entrega, ValorNuevo } from '../src/tipos';
import { CATALOGO, entrarComo, entrega, Rechazo, servidor, tablero } from './servidor';

/** Una API que guarda de verdad lo que le mandan, y avisa si 1.3.2 pasa a 1.3.1. */
function conEntrega(inicial: Entrega = entrega()) {
  let actual = inicial;
  const numero = (codigo: string) => actual.valores.find((v) => v.codigo === codigo)?.cantidad ?? 0;
  const poner = (cambios: Partial<Entrega>) => {
    actual = { ...actual, ...cambios };
    const raro = numero('1.3.2') > numero('1.3.1');
    actual = { ...actual, avisos: raro ? [{ regla: 'A1', mensaje: 'Hay más programados que cesados.', codigos: ['1.3.2', '1.3.1'], explicacion: null }] : [] };
    return actual;
  };
  return servidor({
    'GET catalogo': CATALOGO, 'GET entregas/7': () => poner({}),
    'PUT entregas/7/valores': ({ valores }: { valores: ValorNuevo[] }) => poner({ valores: actual.valores.map((v) => ({ ...v, ...valores.find((n) => n.codigo === v.codigo) })) }),
    'POST entregas/7/sin-actividad': ({ seccion }: { seccion: number }) => poner({ valores: actual.valores.map((v) => (v.codigo.startsWith(`${seccion}.`) ? { ...v, cantidad: v.cantidad ?? 0 } : v)) }),
    'POST entregas/7/enviar': () => poner({ estado: 'Enviada' }),
  });
}
async function abrir() {
  render(<App />);
  await screen.findByRole('navigation', { name: 'Secciones' });
}
const campo = (nombre: string) => screen.getByRole('textbox', { name: nombre });
const boton = (nombre: string | RegExp) => screen.getByRole('button', { name: nombre });
const seccion = (nombre: RegExp) => within(screen.getByRole('navigation', { name: 'Secciones' })).getByRole('button', { name: nombre });

beforeEach(() => { entrarComo('Medico'); location.hash = '/entrega/7'; });

const COMPLETA = entrega({ valores: entrega().valores.map((v) => ({ ...v, cantidad: v.cantidad ?? 0 })) });

describe('llenar el mes', () => {
  test('abre en la primera sección con algo vacío, con el mes anterior y qué contar al lado', async () => {
    conEntrega();
    await abrir();
    expect(screen.getByRole('heading', { name: 'Exámenes médicos' })).toBeVisible();
    expect(campo('Cesados')).toHaveValue('3');
    expect(campo('Programados')).toHaveValue('');
    expect(screen.getByText('Qué contar en 1.3.2')).toBeVisible();
    expect(screen.getAllByText('oct. 4')).toHaveLength(2);
    expect(seccion(/Datos generales/)).toHaveTextContent('Listo');
    expect(seccion(/Exámenes/)).toHaveTextContent('Falta 1');
    expect(seccion(/Exámenes/)).toHaveAttribute('aria-current', 'true');
  });

  test('cuenta al instante lo que se escribe y lo guarda al salir del campo', async () => {
    const pedidos = conEntrega();
    await abrir();
    expect(screen.getByText('2', { selector: '.numero' })).toBeVisible();
    await userEvent.type(campo('Programados'), '2');
    expect(screen.getByText('3', { selector: '.numero' })).toBeVisible();
    expect(pedidos).toEqual([]);
    await userEvent.tab();
    await waitFor(() => expect(pedidos).toEqual([['PUT entregas/7/valores', { valores: [{ codigo: '1.3.2', cantidad: 2, detalle: null }] }]]));
    expect(await screen.findByText(/^Guardado a las \d\d:\d\d$/)).toBeVisible();
  });

  test('con Enter pasa al siguiente campo, y del último al botón de seguir', async () => {
    conEntrega();
    await abrir();
    await userEvent.type(campo('Cesados'), '{Enter}');
    expect(campo('Programados')).toHaveFocus();
    await userEvent.keyboard('1{Enter}');
    expect(boton('Siguiente: Capacitaciones')).toHaveFocus();
    await userEvent.keyboard('{Enter}');
    expect(screen.getByRole('heading', { name: 'Capacitaciones' })).toBeVisible();
    expect(campo('Otros temas')).toHaveFocus();
    expect(boton('Volver a la primera sección')).toBeVisible();
  });

  test('un decimal no se guarda como otro número: se queda y lo explica', async () => {
    const pedidos = conEntrega();
    await abrir();
    await userEvent.type(campo('Programados'), '1.5');
    await userEvent.tab();
    expect(campo('Programados')).toHaveValue('1.5');
    expect(campo('Programados')).toBeInvalid();
    expect(campo('Programados')).toHaveAccessibleDescription(/Escribe un número entero/);
    expect(pedidos).toEqual([]);
    expect(boton('Enviar a revisión')).toBeDisabled();
  });

  test('pide el detalle solo cuando hay algo que detallar', async () => {
    const pedidos = conEntrega();
    await abrir();
    await userEvent.click(seccion(/Capacitaciones/));
    expect(screen.queryByRole('textbox', { name: /Detalle/ })).toBeNull();
    await userEvent.type(campo('Otros temas'), '2');
    await userEvent.type(campo('Detalle de Otros temas'), 'Señalización');
    await userEvent.tab();
    await waitFor(() => expect(pedidos.at(-1)).toEqual(['PUT entregas/7/valores', { valores: [{ codigo: '5.10', cantidad: 2, detalle: 'Señalización' }] }]));
  });

  test('sin actividad pone en 0 solo lo vacío de esa sección', async () => {
    const pedidos = conEntrega();
    await abrir();
    await userEvent.click(boton('Poner 0 en lo vacío'));
    expect(await screen.findByDisplayValue('0')).toBe(campo('Programados'));
    expect(campo('Cesados')).toHaveValue('3');
    expect(pedidos).toEqual([['POST entregas/7/sin-actividad', { seccion: 1 }]]);
    expect(screen.queryByRole('button', { name: 'Poner 0 en lo vacío' })).toBeNull();
  });

  test('dice cuánto falta y lleva directo al campo vacío', async () => {
    conEntrega();
    await abrir();
    await userEvent.click(seccion(/Datos generales/));
    expect(boton('Enviar a revisión')).toBeDisabled();
    expect(screen.getByText('Faltan 2 datos por llenar.')).toBeVisible();
    await userEvent.click(boton('Ir al primero'));
    expect(campo('Programados')).toHaveFocus();
  });

  test('lo que no cuadra se explica junto al campo y después se puede enviar', async () => {
    const pedidos = conEntrega(COMPLETA);
    await abrir();
    await userEvent.click(seccion(/Exámenes/));
    await userEvent.clear(campo('Programados'));
    await userEvent.type(campo('Programados'), '5');
    await userEvent.tab();
    const porque = await screen.findByRole('textbox', { name: /Hay más programados que cesados/ });
    expect(seccion(/Exámenes/)).toHaveTextContent('No cuadra');
    expect(screen.getByText(/Hay 1 número que no cuadra/)).toBeVisible();
    expect(boton('Enviar a revisión')).toBeDisabled();
    await userEvent.type(porque, 'Se citó a cesados de octubre');
    await userEvent.click(boton('Enviar a revisión'));
    expect(await screen.findByText(/te lo devolverán con una nota/)).toBeVisible();
    expect(pedidos.at(-1)).toEqual(['POST entregas/7/enviar', { explicaciones: { A1: 'Se citó a cesados de octubre' } }]);
    expect(campo('Programados')).toBeDisabled();
    expect(screen.queryByRole('button', { name: 'Enviar a revisión' })).toBeNull();
  });

  test('una entrega devuelta muestra qué pidió el supervisor', async () => {
    conEntrega(entrega({ estado: 'Devuelta', observacion: 'Revisa los aptos' }));
    await abrir();
    expect(screen.getByText('Te la devolvieron: «Revisa los aptos»')).toBeVisible();
    expect(campo('Programados')).toBeEnabled();
  });

  test('administración llena por un médico, y sabe que queda a su nombre', async () => {
    entrarComo('Administrador');
    const pedidos = conEntrega({ ...COMPLETA, estado: 'Devuelta', observacion: 'Lo corrige administración' });
    await abrir();
    expect(screen.getByText('Llenas por Ana Ruiz. Cada cambio queda en el historial a tu nombre.')).toBeVisible();
    expect(screen.getByText('Devuelta: «Lo corrige administración»')).toBeVisible();
    expect(screen.getByRole('link', { name: 'Mes' })).toHaveAttribute('aria-current', 'page');
    await userEvent.click(boton('Enviar a revisión'));
    expect(await screen.findByText('Enviado. Para corregir algo, devuélvelo desde el reporte.')).toBeVisible();
    expect(pedidos.map(([ruta]) => ruta)).toEqual(['POST entregas/7/enviar']);
  });

  test('un médico llena lo suyo, sin avisos de más', async () => {
    conEntrega();
    await abrir();
    expect(screen.queryByText(/Llenas por/)).toBeNull();
  });

  test('supervisión no llena, aunque escriba la dirección', async () => {
    entrarComo('Supervisor');
    servidor({ 'GET reportes': tablero(), 'GET reportes/examenes?hasta=2026-11': [] });
    render(<App />);
    expect(await screen.findByRole('heading', { name: '1 empresa espera tu revisión' })).toBeVisible();
  });

  test('una ya enviada solo se mira', async () => {
    conEntrega({ ...COMPLETA, estado: 'Enviada' });
    await abrir();
    expect(campo('Total de trabajadores')).toBeDisabled();
    expect(screen.queryByRole('button', { name: 'Poner 0 en lo vacío' })).toBeNull();
  });

  test('si no se puede guardar, lo dice y no pierde lo escrito', async () => {
    servidor({ 'GET catalogo': CATALOGO, 'GET entregas/7': entrega(), 'PUT entregas/7/valores': new Rechazo(400, 'Esta entrega ya fue enviada.') });
    await abrir();
    await userEvent.type(campo('Programados'), '2');
    await userEvent.tab();
    expect(await screen.findByRole('alert')).toHaveTextContent('Esta entrega ya fue enviada.');
    expect(campo('Programados')).toHaveValue('2');
  });

  test('al cambiar de pantalla guarda lo último que se escribió', async () => {
    const pedidos = conEntrega();
    await abrir();
    await userEvent.type(campo('Programados'), '2');
    location.hash = '/clave';
    await screen.findByRole('heading', { name: 'Cambiar mi clave' });
    await waitFor(() => expect(pedidos).toHaveLength(1));
  });

  test('avisa antes de cerrar la ventana solo si falta guardar', async () => {
    conEntrega();
    await abrir();
    const cerrar = () => { const evento = new Event('beforeunload', { cancelable: true }); dispatchEvent(evento); return evento.defaultPrevented; };
    expect(cerrar()).toBe(false);
    await userEvent.type(campo('Programados'), '2');
    expect(cerrar()).toBe(true);
  });

  test('una entrega ajena no se abre y se puede volver', async () => {
    servidor({ 'GET catalogo': CATALOGO });
    render(<App />);
    expect(await screen.findByRole('alert')).toHaveTextContent('No se encontró');
    expect(screen.getByRole('link', { name: 'InfMen' })).toHaveAttribute('href', '#/');
  });
});

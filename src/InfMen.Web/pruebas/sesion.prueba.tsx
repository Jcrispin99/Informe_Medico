import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, test } from 'vitest';
import { App } from '../src/App';
import { iniciales } from '../src/Fila';
import { entrarComo, estando, Rechazo, resumen, servidor, sesion } from './servidor';

const VACIO = { 'GET entregas': [], 'GET entregas?mes=2026-11': [], 'GET entregas?mes=2026-12': [] };
const sinEmpresas = () => screen.findByRole('heading', { name: 'Todavía no tienes empresas por llenar' });
const escribir = async (campo: string, texto: string) => userEvent.type(screen.getByLabelText(campo), texto);

beforeEach(() => { estando('2026-12-18T15:00:00Z'); });

test('entra con correo y clave, y la sesión sigue al recargar', async () => {
  const pedidos = servidor({ ...VACIO, 'POST sesion': sesion('Medico') });
  render(<App />);
  await escribir('Correo', 'ana@infmen.test');
  await escribir('Clave', 'secreta');
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));
  expect(await sinEmpresas()).toBeVisible();
  expect(screen.getByText(/Ana Ruiz/)).toBeVisible();
  expect(pedidos).toEqual([['POST sesion', { correo: 'ana@infmen.test', clave: 'secreta' }]]);
  expect(sessionStorage.getItem('infmen.sesion')).toContain('"token":"t"');
});

test('si la clave está mal, lo dice y deja corregirla', async () => {
  servidor({ 'POST sesion': new Rechazo(401, 'Correo o clave incorrectos.') });
  render(<App />);
  await escribir('Correo', 'ana@infmen.test');
  await escribir('Clave', 'mala');
  await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('Correo o clave incorrectos.');
  expect(screen.getByRole('button', { name: 'Entrar' })).toBeEnabled();
  expect(screen.getByLabelText('Correo')).toHaveValue('ana@infmen.test');
});

test('salir borra la sesión', async () => {
  entrarComo('Medico');
  servidor(VACIO);
  render(<App />);
  await sinEmpresas();
  await userEvent.click(screen.getByRole('button', { name: 'Salir' }));
  expect(screen.getByRole('button', { name: 'Entrar' })).toBeVisible();
  expect(sessionStorage.getItem('infmen.sesion')).toBeNull();
});

test('si la API dice que la sesión terminó, vuelve a la entrada y explica por qué', async () => {
  entrarComo('Medico');
  servidor({ 'GET entregas': new Rechazo(401, '') });
  render(<App />);
  expect(await screen.findByRole('button', { name: 'Entrar' })).toBeVisible();
  expect(screen.getByRole('alert')).toHaveTextContent('Tu sesión terminó. Vuelve a entrar.');
});

test('una sesión guardada que ya venció no sirve', () => {
  sessionStorage.setItem('infmen.sesion', JSON.stringify(sesion('Medico', '2020-01-01T00:00:00Z')));
  servidor({});
  render(<App />);
  expect(screen.getByRole('button', { name: 'Entrar' })).toBeVisible();
});

test('cambia la clave solo si la nueva se repite igual', async () => {
  entrarComo('Medico');
  location.hash = '/clave';
  const pedidos = servidor({ 'PUT sesion/clave': null });
  render(<App />);
  await escribir('Clave actual', 'vieja');
  await escribir('Clave nueva', 'clave-nueva-larga');
  await escribir('Repite la clave nueva', 'otra');
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar la clave' }));
  expect(screen.getByRole('alert')).toHaveTextContent('no son iguales');
  expect(pedidos).toEqual([]);
  await userEvent.clear(screen.getByLabelText('Repite la clave nueva'));
  await escribir('Repite la clave nueva', 'clave-nueva-larga');
  await userEvent.click(screen.getByRole('button', { name: 'Cambiar la clave' }));
  expect(await screen.findByText('Listo: tu clave cambió.')).toBeVisible();
  expect(screen.queryByRole('alert')).toBeNull();
  expect(pedidos).toEqual([['PUT sesion/clave', { actual: 'vieja', nueva: 'clave-nueva-larga' }]]);
});

test.each([['Minera Ejemplo S.A.C.', 'ME'], ['Constructora Los Pinos', 'CP'], ['Pesquera', 'PE'], ['Textiles del Centro S.A.', 'TC'], ['ñandú', 'ÑA']])('las letras de %s son %s', (nombre, letras) =>
  expect(iniciales(nombre)).toBe(letras));

test('el médico ve primero lo que falta, con su plazo y lo que le escribieron', async () => {
  entrarComo('Medico');
  servidor({
    'GET entregas': [resumen(), resumen({ id: 8, llenos: 0, empresa: { id: 2, razonSocial: 'Pesquera' }, limite: '2020-12-05' }), resumen({ id: 9, estado: 'Devuelta', observacion: 'Revisa los aptos', empresa: { id: 3, razonSocial: 'Textiles' } })],
    'GET entregas?mes=2026-11': [resumen(), resumen({ id: 10, estado: 'Enviada', empresa: { id: 4, razonSocial: 'Valle' } })],
    'GET entregas?mes=2026-12': [resumen({ id: 11, mes: '2026-12' }), resumen({ id: 12, mes: '2026-12', estado: 'Enviada', empresa: { id: 4, razonSocial: 'Valle' } })],
  });
  render(<App />);
  expect(await screen.findByRole('heading', { name: 'Te falta enviar 3 reportes' })).toBeVisible();
  expect(screen.getAllByRole('listitem').map((li) => li.textContent)).toEqual([
    'Minera Ejemplo S.A.C.Orden OS-15, noviembre de 2026, hasta el 5 de diciembre2 de 4', 'PesqueraOrden OS-15, noviembre de 2026, venció el 5 de diciembreSin empezar',
    'TextilesOrden OS-15, noviembre de 2026, hasta el 5 de diciembreTe la devolvieronTe escribieron: «Revisa los aptos»', 'ValleOrden OS-15, noviembre de 2026Enviada', 'ValleOrden OS-15, diciembre de 2026Enviada',
  ]);
  await userEvent.click(screen.getByRole('button', { name: /Minera/ }));
  expect(location.hash).toBe('#/entrega/7');
});

describe('el pie de página', () => {
  const pie = () => screen.getByRole('contentinfo');

  test('está en la entrada, con el año en curso y quién lo desarrolló', () => {
    estando('2027-03-10T15:00:00Z');
    render(<App />);
    expect(pie()).toHaveTextContent('© 2027 InfMen. Todos los derechos reservados. Desarrollado por ikoodev.com');
    const enlace = within(pie()).getByRole('link', { name: 'ikoodev.com' });
    expect(enlace).toHaveAttribute('href', 'https://ikoodev.com');
    // Se abre aparte, para que un médico no pierda la pantalla que está llenando.
    expect(enlace).toHaveAttribute('target', '_blank');
  });

  test('sigue ahí con la sesión abierta', async () => {
    entrarComo('Administrador');
    location.hash = '/clave';
    servidor({});
    render(<App />);
    expect(await screen.findByRole('heading', { name: 'Cambiar mi clave' })).toBeVisible();
    expect(pie()).toHaveTextContent('Todos los derechos reservados');
  });
});

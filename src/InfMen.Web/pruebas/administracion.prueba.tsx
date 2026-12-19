import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, test, vi } from 'vitest';
import { App } from '../src/App';
import type { Empresa, Rol } from '../src/tipos';
import { CATALOGO, cuenta, empresa, enLista, entrarComo, estando, Rechazo, reporte, servidor, suma, tablero } from './servidor';

const boton = (nombre: string | RegExp) => screen.getByRole('button', { name: nombre });
const pulsar = async (nombre: string | RegExp) => userEvent.click(await screen.findByRole('button', { name: nombre }));
const escribir = async (campo: string | RegExp, texto: string) => {
  await userEvent.clear(screen.getByLabelText(campo));
  await userEvent.type(screen.getByLabelText(campo), texto);
};
const filas = () => screen.getAllByRole('listitem').map((li) => li.textContent);
const LUIS = { id: 21, nombre: 'Luis Soto', activo: true };
const CUENTAS = [cuenta(), cuenta({ ...LUIS, correo: 'luis@infmen.test', colegiatura: null }), cuenta({ id: 22, nombre: 'Carla Mendoza', correo: 'carla@infmen.test', rol: 'Supervisor', colegiatura: null })];

async function abrir(hash: string, rutas: Record<string, unknown>, rol: Rol = 'Administrador') {
  entrarComo(rol);
  location.hash = hash;
  const pedidos = servidor(rutas);
  render(<App />);
  await screen.findByRole('heading', { level: 1 });
  return pedidos;
}
const MEDICOS = [{ id: 20, nombre: 'Ana Ruiz', activo: true }, LUIS];
const abrirFicha = (datos: Empresa = empresa(), rutas = {}, rol?: Rol) => abrir('/empresas/1', { 'GET empresas/1': datos, 'GET medicos': MEDICOS, ...rutas }, rol);

describe('moverse por la administración', () => {
  test('administración tiene tres lugares', async () => {
    await abrir('/empresas', { 'GET empresas': [enLista()] });
    const lugares = screen.getByRole('navigation', { name: 'Lugares' });
    expect(within(lugares).getAllByRole('link').map((a) => [a.textContent, a.getAttribute('href'), a.getAttribute('aria-current')])).toEqual([['Mes', '#/', null], ['Empresas', '#/empresas', 'page'], ['Usuarios', '#/usuarios', null]]);
  });

  test.each([['/', 'Mes'], ['/mes/2026-10', 'Mes'], ['/reporte/3', 'Mes'], ['/empresa/1/2026-11', 'Mes'], ['/usuarios', 'Usuarios']])('en %s está marcado el lugar %s', async (hash, lugar) => {
    await abrir(hash, { 'GET reportes': tablero(), 'GET reportes?mes=2026-10': tablero(), 'GET reportes/examenes?hasta=2026-11': [], 'GET reportes/3': reporte(), 'GET reportes/empresa/1?mes=2026-11': suma(), 'GET catalogo': CATALOGO, 'GET usuarios': CUENTAS });
    expect(within(screen.getByRole('navigation', { name: 'Lugares' })).getAllByRole('link', { current: 'page' }).map((a) => a.textContent)).toEqual([lugar]);
  });

  test('supervisión carga empresas, pero no usuarios, aunque escriba la dirección', async () => {
    await abrir('/usuarios', { 'GET reportes': tablero(), 'GET reportes/examenes?hasta=2026-11': [] }, 'Supervisor');
    expect(screen.getByRole('heading', { name: 'Todas las empresas' })).toBeVisible();
    expect(within(screen.getByRole('navigation', { name: 'Lugares' })).getAllByRole('link').map((a) => a.textContent)).toEqual(['Mes', 'Empresas']);
    expect(screen.getByText('Ana Ruiz, supervisión')).toBeVisible();
  });

  test('un médico no tiene otros lugares, aunque escriba la dirección', async () => {
    entrarComo('Medico');
    location.hash = '/empresas';
    estando('2026-12-18T15:00:00Z');
    servidor({ 'GET entregas': [], 'GET entregas?mes=2026-11': [], 'GET entregas?mes=2026-12': [] });
    render(<App />);
    expect(await screen.findByRole('heading', { name: 'Todavía no tienes empresas por llenar' })).toBeVisible();
    expect(screen.queryByRole('navigation', { name: 'Lugares' })).toBeNull();
  });

  test.each<Rol>(['Administrador', 'Supervisor'])('desde el mes, %s llega a la ficha de una empresa sin orden', async (rol) => {
    const sinReporte = [{ id: 9, razonSocial: 'Servicios Lima', ordenNumero: null, falta: 'Orden' as const, motivo: 'No tiene orden de servicio en ese mes.' }];
    await abrir('/', { 'GET reportes': tablero({ reportes: [], sinReporte }), 'GET catalogo': CATALOGO, 'GET reportes/empresa/9?mes=2026-11': suma({ empresa: { id: 9, razonSocial: 'Servicios Lima' }, ordenes: [], sinReporte }) }, rol);
    await userEvent.click(screen.getByRole('link', { name: /Servicios Lima/ }));
    expect(await screen.findByRole('link', { name: 'Ver la ficha de la empresa' })).toHaveAttribute('href', '#/empresas/9');
  });

  test.each<Rol>(['Administrador', 'Supervisor'])('recién instalado, el mes lleva a %s a agregar la primera empresa', async (rol) => {
    await abrir('/', { 'GET reportes': tablero({ reportes: [], sinReporte: [] }) }, rol);
    expect(screen.getByRole('link', { name: 'Agregar la primera empresa' })).toHaveAttribute('href', '#/empresas/nueva');
  });
});

describe('las empresas', () => {
  test('la lista dice a cuáles les falta la orden y abre la ficha', async () => {
    await abrir('/empresas', { 'GET empresas': [enLista(), enLista({ id: 2, razonSocial: 'Pesquera', ordenesVigentes: [] }), enLista({ id: 3, razonSocial: 'Textiles', activa: false, ordenesVigentes: [] })], 'GET empresas/2': empresa({ id: 2, razonSocial: 'Pesquera' }), 'GET medicos': MEDICOS });
    expect(screen.getByRole('heading', { name: '1 empresa no está lista' })).toBeVisible();
    expect(filas()).toEqual(['Minera Ejemplo S.A.C.RUC 20123456786, orden OS-15, titular Ana RuizLista', 'PesqueraRUC 20123456786Sin orden vigente', 'TextilesRUC 20123456786Desactivada']);
    expect(screen.getByText('1', { selector: '.numero' })).toHaveTextContent('1/2');
    await pulsar(/Pesquera/);
    expect(await screen.findByText(/^Pesquera, RUC/)).toBeVisible();
  });

  test.each([[[], 'Todavía no hay empresas'], [[enLista()], 'Todas las empresas están listas'], [[enLista({ ordenesVigentes: [] }), enLista({ id: 2, ordenesVigentes: [{ numero: 'OS-15', titular: null }] })], '2 empresas no están listas']])('el título resume la lista', async (lista, titulo) => {
    await abrir('/empresas', { 'GET empresas': lista });
    expect(screen.getByRole('heading', { name: titulo })).toBeVisible();
  });

  test('la lista nombra todas las órdenes vigentes de una empresa', async () => {
    await abrir('/empresas', { 'GET empresas': [enLista({ ordenesVigentes: [{ numero: 'OS-15', titular: 'Ana Ruiz' }, { numero: 'OS-16', titular: 'Luis Soto' }] })] });
    expect(filas()).toEqual(['Minera Ejemplo S.A.C.RUC 20123456786, orden OS-15, titular Ana Ruiz, orden OS-16, titular Luis SotoLista']);
  });

  test('la lista dice a qué empresa le falta elegir un titular, y no la cuenta como lista', async () => {
    await abrir('/empresas', { 'GET empresas': [enLista(), enLista({ id: 2, razonSocial: 'Pesquera', ordenesVigentes: [{ numero: 'OS-15', titular: 'Ana Ruiz' }, { numero: 'OS-16', titular: null }] })] });
    expect(filas()[1]).toBe('PesqueraRUC 20123456786, orden OS-15, titular Ana Ruiz, orden OS-16, sin titularFalta un titular');
    expect(screen.getByText('1', { selector: '.numero' })).toHaveTextContent('1/2');
    expect(screen.getByRole('heading', { name: '1 empresa no está lista' })).toBeVisible();
  });

  test('agregar una empresa lleva a su ficha, en lo primero que le falta', async () => {
    const nueva = empresa({ medicos: [], ordenes: [] });
    const pedidos = await abrir('/empresas/nueva', { 'POST empresas': nueva, 'GET empresas/1': nueva, 'GET medicos': MEDICOS });
    await escribir('RUC', ' 20123456786 ');
    await escribir('Razón social', 'Minera Ejemplo S.A.C.');
    await pulsar('Agregar la empresa');
    expect(await screen.findByRole('heading', { name: 'Órdenes de servicio' })).toBeVisible();
    expect(location.hash).toBe('#/empresas/1');
    expect(pedidos).toEqual([['POST empresas', { ruc: '20123456786', razonSocial: 'Minera Ejemplo S.A.C.', nombreComercial: null, direccion: null, correo: null, telefono: null, contacto: null }]]);
  });

  test('si el RUC está repetido lo dice y no borra lo escrito', async () => {
    await abrir('/empresas/nueva', { 'POST empresas': new Rechazo(409, 'Ya hay otra empresa con el RUC 20123456786.') });
    await escribir('RUC', '20123456786');
    await escribir('Razón social', 'Minera');
    await pulsar('Agregar la empresa');
    expect(await screen.findByRole('alert')).toHaveTextContent('Ya hay otra empresa');
    expect(screen.getByLabelText('Razón social')).toHaveValue('Minera');
    expect(boton('Agregar la empresa')).toBeEnabled();
  });
});

describe('la ficha de una empresa', () => {
  const partes = () => within(screen.getByRole('navigation', { name: 'Partes de la ficha' })).getAllByRole('button').map((b) => b.textContent);

  test('una empresa completa abre en sus datos, y se corrigen', async () => {
    const pedidos = await abrirFicha(undefined, { 'PUT empresas/1': empresa({ telefono: '999' }) });
    expect(screen.getByRole('heading', { name: 'Datos' })).toBeVisible();
    expect(screen.getByLabelText('Dirección (opcional)')).toHaveValue('Av. Uno 123');
    await escribir('Teléfono (opcional)', '999');
    await pulsar('Guardar los datos');
    expect(await screen.findByText('Guardado.')).toBeVisible();
    expect(pedidos).toEqual([['PUT empresas/1', { ruc: '20123456786', razonSocial: 'Minera Ejemplo S.A.C.', nombreComercial: null, direccion: 'Av. Uno 123', correo: null, telefono: '999', contacto: null }]]);
  });

  test('desactivar pide confirmar, manda los datos tal como estaban y se puede deshacer', async () => {
    const pedidos = await abrirFicha(undefined, { 'PUT empresas/1': ({ activa }: { activa: boolean }) => empresa({ activa }) });
    await pulsar('Desactivar la empresa');
    expect(pedidos).toEqual([]);
    expect(screen.getByText(/Lo ya hecho se conserva/)).toBeVisible();
    await pulsar('Sí, desactivar');
    await pulsar('Volver a activar la empresa');
    expect(await screen.findByRole('button', { name: 'Desactivar la empresa' })).toBeVisible();
    const DATOS = { ruc: '20123456786', razonSocial: 'Minera Ejemplo S.A.C.', nombreComercial: null, direccion: 'Av. Uno 123', correo: null, telefono: null, contacto: null };
    expect(pedidos).toEqual([['PUT empresas/1', { ...DATOS, activa: false }], ['PUT empresas/1', { ...DATOS, activa: true }]]);
  });

  test('el índice dice qué falta', async () => {
    await abrirFicha(empresa({ ordenes: [], medicos: [{ id: 50, medico: LUIS, desde: '2020-01-01', hasta: '2020-12-31', ordenes: [] }] }));
    expect(partes()).toEqual(['DatosListo', 'LogoSin logo', 'Órdenes de servicioNinguna vigente', 'MédicosNinguno hoy']);
    expect(screen.getByRole('heading', { name: 'Órdenes de servicio' })).toBeVisible();
  });

  test('una orden vigente sin titular todavía no está lista', async () => {
    const [orden] = empresa().ordenes;
    await abrirFicha(empresa({ ordenes: [orden!, { ...orden!, id: 61, numero: 'OS-16', titular: null }] }));
    expect(partes()[2]).toBe('Órdenes de servicioFalta un titular');
    expect(screen.getByRole('heading', { name: 'Órdenes de servicio' })).toBeVisible();
  });

  test('cuenta las partes listas, y basta un médico que atienda hoy', async () => {
    const antiguo = { id: 51, medico: LUIS, desde: '2020-01-01', hasta: '2020-12-31', ordenes: [] };
    await abrirFicha(empresa({ medicos: [...empresa().medicos, antiguo] }));
    expect(partes()).toEqual(['DatosListo', 'LogoSin logo', 'Órdenes de servicioListo', 'MédicosListo']);
    expect(screen.getByText('/4').parentElement).toHaveTextContent('3/4');
  });

  test('cada parte muestra solo lo suyo', async () => {
    await abrirFicha();
    const deCadaParte = () => ({
      datos: screen.queryByRole('button', { name: 'Guardar los datos' }) !== null,
      logo: screen.queryByLabelText('Imagen del logo') !== null,
      ordenes: screen.queryByRole('button', { name: 'Agregar una orden' }) !== null,
      medicos: screen.queryByRole('button', { name: 'Asignar un médico' }) !== null,
    });
    const NADA = { datos: false, logo: false, ordenes: false, medicos: false };
    expect(deCadaParte()).toEqual({ ...NADA, datos: true });
    await pulsar(/^Logo/);
    expect(deCadaParte()).toEqual({ ...NADA, logo: true });
    await pulsar(/^Órdenes/);
    expect(deCadaParte()).toEqual({ ...NADA, ordenes: true });
    await pulsar(/^Médicos/);
    expect(deCadaParte()).toEqual({ ...NADA, medicos: true });
  });

  test('a una orden que ya terminó no se le pide titular', async () => {
    const [orden] = empresa().ordenes;
    await abrirFicha(empresa({ ordenes: [orden!, { ...orden!, id: 61, numero: 'OS-9', fechaContratacion: '2020-01-01', fechaFin: '2020-12-31', titular: null }] }));
    expect(partes()[2]).toBe('Órdenes de servicioListo');
  });

  test('sube el logo y muestra el nuevo, no el que ya tenía', async () => {
    let subido = 0;
    URL.createObjectURL = vi.fn(() => `blob:logo-${subido}`);
    const pedidos = await abrirFicha(empresa({ tieneLogo: true }), { 'GET empresas/1/logo': () => new Blob(['png']), 'PUT empresas/1/logo': () => { subido += 1; return null; } });
    expect(await screen.findByAltText('Logo de Minera Ejemplo S.A.C.')).toHaveAttribute('src', 'blob:logo-0');
    await pulsar(/^Logo/);
    const archivo = new File(['png'], 'logo.png', { type: 'image/png' });
    await userEvent.upload(screen.getByLabelText('Imagen del logo'), archivo);
    await waitFor(() => expect(screen.getByAltText('Logo de Minera Ejemplo S.A.C.')).toHaveAttribute('src', 'blob:logo-1'));
    expect(pedidos).toEqual([['PUT empresas/1/logo', { archivo }]]);
  });

  test('sin logo no lo pide, y tras subirlo el índice cambia', async () => {
    URL.createObjectURL = vi.fn(() => 'blob:logo');
    await abrirFicha(empresa(), { 'GET empresas/1/logo': () => new Blob(['png']), 'PUT empresas/1/logo': null });
    expect(vi.mocked(fetch).mock.calls.map(([url]) => url)).not.toContain('/api/empresas/1/logo');
    await pulsar(/^Logo/);
    await userEvent.upload(screen.getByLabelText('Imagen del logo'), new File(['png'], 'logo.png', { type: 'image/png' }));
    expect(await screen.findByRole('button', { name: /^Logo ?Listo$/ })).toBeVisible();
  });
});

test('si el logo no sirve, dice por qué', async () => {
  await abrirFicha(empresa(), { 'PUT empresas/1/logo': new Rechazo(400, 'El logo no puede pesar más de 1 MB.') });
  await pulsar(/^Logo/);
  await userEvent.upload(screen.getByLabelText('Imagen del logo'), new File(['x'], 'enorme.png', { type: 'image/png' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('1 MB');
  expect(screen.getByRole('button', { name: /^Logo ?Sin logo$/ })).toBeVisible();
});

describe('los médicos de una empresa', () => {
  const enMedicos = async (datos?: Empresa, rutas = {}, rol?: Rol) => { const pedidos = await abrirFicha(datos, rutas, rol); await pulsar(/^Médicos/); return pedidos; };

  test('asigna a un médico activo, sin fecha de fin si no se pone', async () => {
    const pedidos = await enMedicos(empresa({ medicos: [], ordenes: [] }), { 'POST empresas/1/medicos': empresa({ ordenes: [] }) });
    await pulsar('Asignar un médico');
    expect(screen.queryByRole('button', { name: 'Asignar un médico' })).toBeNull();
    expect(within(screen.getByLabelText('Médico')).getAllByRole('option').map((o) => o.textContent)).toEqual(['Elige', 'Ana Ruiz', 'Luis Soto']);
    await userEvent.selectOptions(screen.getByLabelText('Médico'), 'Ana Ruiz');
    await escribir('Atiende desde (opcional)', '2026-01-01');
    await pulsar('Asignar');
    expect(await screen.findByText('Desde el 1 de enero de 2026')).toBeVisible();
    expect(pedidos).toEqual([['POST empresas/1/medicos', { medicoId: 20, desde: '2026-01-01', hasta: null, ordenes: [] }]]);
    expect(screen.queryByLabelText('Médico')).toBeNull();
  });

  test('para asignar basta elegir al médico: sin fechas, atiende siempre', async () => {
    const sinFechas = empresa({ ordenes: [], medicos: [{ ...empresa().medicos[0]!, desde: null }] });
    const pedidos = await enMedicos(empresa({ medicos: [], ordenes: [] }), { 'POST empresas/1/medicos': sinFechas });
    await pulsar('Asignar un médico');
    await userEvent.selectOptions(screen.getByLabelText('Médico'), 'Ana Ruiz');
    await pulsar('Asignar');
    expect(await screen.findByText('Sin límite de fechas')).toBeVisible();
    expect(pedidos).toEqual([['POST empresas/1/medicos', { medicoId: 20, desde: null, hasta: null, ordenes: [] }]]);
    expect(screen.getByRole('button', { name: /^Médicos ?Listo$/ })).toBeVisible();
  });

  test.each<Rol>(['Administrador', 'Supervisor'])('%s crea un médico sin salir de la ficha, y queda elegido para asignarlo', async (rol) => {
    const pedidos = await enMedicos(empresa({ medicos: [], ordenes: [] }), { 'POST medicos': { id: 23, nombre: 'Berta Díaz', activo: true } }, rol);
    await pulsar('Crear un médico');
    expect(screen.queryByRole('button', { name: /un médico$/ })).toBeNull();
    await escribir('Nombre', 'Berta Díaz');
    await escribir('Correo', 'berta@infmen.test');
    await escribir('Colegiatura (opcional)', 'CMP-9');
    await escribir(/^Clave inicial/, 'clave-inicial-larga');
    await pulsar('Crear');
    expect(await screen.findByLabelText('Médico')).toHaveValue('23');
    await waitFor(() => expect(boton('Asignar')).toBeEnabled());
    expect(screen.queryByText('Guardado.')).toBeNull();
    expect(within(screen.getByLabelText('Médico')).getAllByRole('option').map((o) => o.textContent)).toEqual(['Elige', 'Ana Ruiz', 'Berta Díaz', 'Luis Soto']);
    expect(pedidos).toEqual([['POST medicos', { nombre: 'Berta Díaz', correo: 'berta@infmen.test', colegiatura: 'CMP-9', clave: 'clave-inicial-larga' }]]);
  });

  test('si cancela tras crearlo, la cuenta queda y ya no está elegida', async () => {
    await enMedicos(undefined, { 'POST medicos': { id: 23, nombre: 'Berta Díaz', activo: true } });
    expect(screen.queryByText('Todavía no hay médicos con acceso.')).toBeNull();
    await pulsar('Crear un médico');
    await escribir('Nombre', 'Berta Díaz');
    await escribir('Correo', 'berta@infmen.test');
    await escribir(/^Clave inicial/, 'clave-inicial-larga');
    await pulsar('Crear');
    await screen.findByLabelText('Médico');
    await pulsar('Cancelar');
    await pulsar('Asignar un médico');
    expect(screen.getByLabelText('Médico')).toHaveValue('');
    expect(within(screen.getByLabelText('Médico')).getByRole('option', { name: 'Berta Díaz' })).toBeVisible();
  });

  test('sin médicos creados, empieza por crear uno', async () => {
    await enMedicos(empresa({ medicos: [], ordenes: [] }), { 'GET medicos': [] });
    expect(screen.getByText('Todavía no hay médicos con acceso.')).toBeVisible();
    expect(screen.queryByRole('button', { name: 'Asignar un médico' })).toBeNull();
    await pulsar('Crear un médico');
    await pulsar('Cancelar');
    expect(boton('Crear un médico')).toBeVisible();
  });

  const OS16 = { ...empresa().ordenes[0]!, id: 61, numero: 'OS-16' };
  const [ANA_ASIGNADA] = empresa().medicos;
  const marcadas = () => within(screen.getByRole('group', { name: 'Órdenes que atiende' })).getAllByRole('checkbox', { checked: true }).map((c) => c.closest('label')?.textContent);
  const marcar = (orden: string) => userEvent.click(screen.getByRole('checkbox', { name: orden }));

  test('un médico nuevo atiende todas las órdenes, o solo las que se marquen', async () => {
    const pedidos = await enMedicos(empresa({ ordenes: [empresa().ordenes[0]!, OS16] }), { 'POST empresas/1/medicos': empresa() });
    await pulsar('Asignar un médico');
    expect(marcadas()).toEqual(['Todas, también las que se agreguen después']);
    expect(screen.getByLabelText('Atiende desde (opcional)')).toHaveAccessibleDescription('Déjalo vacío si atiende siempre.');
    expect(screen.queryByText(/Los meses ya abiertos no cambian/)).toBeNull();
    await userEvent.selectOptions(screen.getByLabelText('Médico'), 'Luis Soto');
    await marcar('OS-15');
    await marcar('OS-16');
    expect(marcadas()).toEqual(['OS-15', 'OS-16']);
    await marcar('OS-15');
    expect(marcadas()).toEqual(['OS-16']);
    await pulsar('Asignar');
    await waitFor(() => expect(pedidos).toEqual([['POST empresas/1/medicos', { medicoId: 21, desde: null, hasta: null, ordenes: [61] }]]));
  });

  test('sin ninguna orden marcada vuelve a atender todas, y «Todas» quita las demás', async () => {
    const pedidos = await enMedicos(empresa({ ordenes: [empresa().ordenes[0]!, OS16], medicos: [{ ...ANA_ASIGNADA!, ordenes: [60] }] }), { 'PUT empresas/1/medicos/50': empresa() });
    await pulsar('Cambiar fechas y órdenes de Ana Ruiz');
    expect(marcadas()).toEqual(['OS-15']);
    expect(screen.getByText(/Los meses ya abiertos no cambian/)).toBeVisible();
    await marcar('OS-15');
    expect(marcadas()).toEqual(['Todas, también las que se agreguen después']);
    await marcar('OS-16');
    await marcar('OS-15');
    await marcar('Todas, también las que se agreguen después');
    expect(marcadas()).toEqual(['Todas, también las que se agreguen después']);
    await marcar('Todas, también las que se agreguen después');
    expect(marcadas()).toEqual(['Todas, también las que se agreguen después']);
    await pulsar('Guardar los cambios');
    await waitFor(() => expect(pedidos).toEqual([['PUT empresas/1/medicos/50', { medicoId: 20, desde: '2026-01-01', hasta: null, ordenes: [] }]]));
  });

  test('cada renglón dice qué órdenes atiende', async () => {
    await enMedicos(empresa({ ordenes: [empresa().ordenes[0]!, OS16, { ...OS16, id: 62, numero: 'OS-17' }], medicos: [ANA_ASIGNADA!, { id: 51, medico: LUIS, desde: null, hasta: null, ordenes: [62, 60] }] }));
    expect(screen.getByText('Ana Ruiz').parentElement).toHaveTextContent(/Todas las órdenes$/);
    expect(screen.getByText('Luis Soto').parentElement).toHaveTextContent(/Solo OS-15, OS-17$/);
  });

  test('sin órdenes todavía, no pregunta cuáles atiende', async () => {
    await enMedicos(empresa({ ordenes: [] }));
    expect(screen.getByText('Ana Ruiz').parentElement).not.toHaveTextContent('órdenes');
    await pulsar('Asignar un médico');
    expect(screen.queryByRole('group')).toBeNull();
  });

  test('cambia las fechas', async () => {
    const pedidos = await enMedicos(undefined, { 'PUT empresas/1/medicos/50': empresa({ medicos: [{ id: 50, medico: LUIS, desde: '2026-01-01', hasta: '2026-12-31', ordenes: [] }] }) });
    await pulsar('Cambiar fechas y órdenes de Ana Ruiz');
    expect(screen.getByLabelText('Atiende desde (opcional)')).toHaveValue('2026-01-01');
    await escribir('Hasta (opcional)', '2026-12-31');
    await pulsar('Guardar los cambios');
    expect(await screen.findByText('Del 1 de enero de 2026 al 31 de diciembre de 2026')).toBeVisible();
    expect(pedidos).toEqual([['PUT empresas/1/medicos/50', { medicoId: 20, desde: '2026-01-01', hasta: '2026-12-31', ordenes: [] }]]);
    expect(screen.queryByRole('button', { name: 'Guardar los cambios' })).toBeNull();
    await pulsar('Cambiar fechas y órdenes de Luis Soto');
    expect(screen.getByLabelText('Hasta (opcional)')).toHaveValue('2026-12-31');
  });

  test('avisa quién ya no tiene acceso', async () => {
    await enMedicos(empresa({ medicos: [...empresa().medicos, { id: 51, medico: { ...LUIS, activo: false }, desde: '2026-01-01', hasta: null, ordenes: [] }] }));
    expect(filas().filter((f) => f?.includes('Desde el'))).toEqual([expect.stringMatching(/^Ana RuizDesde/), expect.stringMatching(/^Luis Soto, sin accesoDesde/)]);
  });

  test('quita a un médico asignado por error', async () => {
    const otro = { id: 51, medico: LUIS, desde: '2026-01-01', hasta: null, ordenes: [] };
    const pedidos = await enMedicos(empresa({ medicos: [...empresa().medicos, otro] }), { 'DELETE empresas/1/medicos/51': empresa() });
    expect(screen.queryByText(/Si dejó de atender/)).toBeNull();
    await pulsar('Quitar a Luis Soto');
    await pulsar('Sí, quitar');
    await waitFor(() => expect(screen.queryByText('Luis Soto')).toBeNull());
    expect(pedidos.map(([ruta]) => ruta)).toEqual(['DELETE empresas/1/medicos/51']);
  });

  test('quitar pide confirmar, y si la regla lo impide dice por qué', async () => {
    const pedidos = await enMedicos(undefined, { 'DELETE empresas/1/medicos/50': new Rechazo(400, 'El médico titular de la orden OS-15 debe estar asignado a ella.') });
    await pulsar('Quitar a Ana Ruiz');
    expect(screen.getByText(/Si dejó de atender/)).toBeVisible();
    await pulsar('Cancelar');
    expect(pedidos).toEqual([]);
    await pulsar('Quitar a Ana Ruiz');
    await pulsar('Sí, quitar');
    expect(await screen.findByRole('alert')).toHaveTextContent('debe estar asignado');
    expect(screen.getByText('Ana Ruiz')).toBeVisible();
  });
});

describe('las órdenes de servicio', () => {
  const titulares = () => within(screen.getByLabelText('Médico titular (opcional)')).getAllByRole('option').map((o) => o.textContent);
  const enOrdenes = async (datos?: Empresa, rutas = {}) => { const pedidos = await abrirFicha(datos, rutas); await pulsar(/^Órdenes/); return pedidos; };

  test('agrega una orden con su titular, elegido entre los médicos de la empresa', async () => {
    const medicos = [...empresa().medicos, { id: 51, medico: LUIS, desde: '2026-01-01', hasta: null, ordenes: [] }, { id: 52, medico: LUIS, desde: '2025-01-01', hasta: '2025-12-31', ordenes: [] }];
    const pedidos = await enOrdenes(empresa({ medicos, ordenes: [] }), { 'POST empresas/1/ordenes': empresa({ medicos }) });
    await pulsar('Agregar una orden');
    expect(titulares()).toEqual(['Todavía no', 'Ana Ruiz', 'Luis Soto']);
    await escribir('Número de orden', 'OS-15');
    await escribir('Fecha de contratación', '2026-01-01');
    await userEvent.selectOptions(screen.getByLabelText('Médico titular (opcional)'), 'Ana Ruiz');
    await pulsar('Guardar la orden');
    expect(await screen.findByText('OS-15')).toBeVisible();
    expect(pedidos).toEqual([['POST empresas/1/ordenes', { numero: 'OS-15', titularId: 20, fechaContratacion: '2026-01-01', fechaFin: null }]]);
  });

  test('cambia una orden', async () => {
    const pedidos = await enOrdenes(undefined, { 'PUT empresas/1/ordenes/60': empresa({ ordenes: [{ ...empresa().ordenes[0]!, fechaFin: '2026-12-31' }] }) });
    await pulsar('Cambiar la orden OS-15');
    expect(screen.getByLabelText('Médico titular (opcional)')).toHaveValue('20');
    await escribir('Fecha de fin (opcional)', '2026-12-31');
    await pulsar('Guardar la orden');
    expect(await screen.findByText('Titular: Ana Ruiz. Del 1 de enero de 2026 al 31 de diciembre de 2026')).toBeVisible();
    expect(pedidos).toEqual([['PUT empresas/1/ordenes/60', { numero: 'OS-15', titularId: 20, fechaContratacion: '2026-01-01', fechaFin: '2026-12-31' }]]);
  });

  test('se agrega una orden antes que los médicos, y queda sin titular', async () => {
    const sinTitular = empresa({ medicos: [], ordenes: [{ ...empresa().ordenes[0]!, titular: null }] });
    const pedidos = await enOrdenes(empresa({ medicos: [], ordenes: [] }), { 'POST empresas/1/ordenes': sinTitular });
    await pulsar('Agregar una orden');
    expect(screen.queryByLabelText(/Médico titular/)).toBeNull();
    expect(screen.getByText(/Cuando asignes a quien la atienda/)).toBeVisible();
    await escribir('Número de orden', 'OS-15');
    await escribir('Fecha de contratación', '2026-01-01');
    await pulsar('Guardar la orden');
    expect(await screen.findByText(/^Sin titular/)).toHaveTextContent('Sin titular: no abre su mes. Desde el 1 de enero de 2026');
    expect(pedidos).toEqual([['POST empresas/1/ordenes', { numero: 'OS-15', titularId: null, fechaContratacion: '2026-01-01', fechaFin: null }]]);
  });

  test('a una orden sin titular se le elige después, sin perder sus otros datos', async () => {
    const sinTitular = { ...empresa().ordenes[0]!, fechaFin: '2026-12-31', titular: null };
    const pedidos = await enOrdenes(empresa({ ordenes: [sinTitular] }), { 'PUT empresas/1/ordenes/60': empresa({ ordenes: [{ ...sinTitular, titular: MEDICOS[0]! }] }) });
    await pulsar('Cambiar la orden OS-15');
    const titular = screen.getByLabelText('Médico titular (opcional)');
    expect(titular).toHaveValue('');
    expect(titular).toHaveAccessibleDescription(/Sin titular, la orden no abre su mes/);
    await userEvent.selectOptions(titular, 'Ana Ruiz');
    await pulsar('Guardar la orden');
    expect(await screen.findByText(/^Titular: Ana Ruiz/)).toBeVisible();
    expect(pedidos).toEqual([['PUT empresas/1/ordenes/60', { numero: 'OS-15', titularId: 20, fechaContratacion: '2026-01-01', fechaFin: '2026-12-31' }]]);
    expect(screen.queryByRole('button', { name: 'Guardar la orden' })).toBeNull();
  });

  test('cancelar cierra la orden sin guardar', async () => {
    const pedidos = await enOrdenes();
    await pulsar('Cambiar la orden OS-15');
    await pulsar('Cancelar');
    expect(screen.queryByRole('button', { name: 'Guardar la orden' })).toBeNull();
    expect(pedidos).toEqual([]);
  });

  test('con médicos, el titular se puede dejar para después o quitar', async () => {
    const pedidos = await enOrdenes(undefined, { 'PUT empresas/1/ordenes/60': empresa() });
    await pulsar('Cambiar la orden OS-15');
    await userEvent.selectOptions(screen.getByLabelText('Médico titular (opcional)'), 'Todavía no');
    await pulsar('Guardar la orden');
    await waitFor(() => expect(pedidos).toEqual([['PUT empresas/1/ordenes/60', { numero: 'OS-15', titularId: null, fechaContratacion: '2026-01-01', fechaFin: null }]]));
  });

  test('de titular solo se puede elegir a quien atiende esa orden', async () => {
    const [orden] = empresa().ordenes;
    const medicos = [...empresa().medicos, { id: 51, medico: LUIS, desde: null, hasta: null, ordenes: [61] }];
    await enOrdenes(empresa({ medicos, ordenes: [orden!, { ...orden!, id: 61, numero: 'OS-16' }] }));
    await pulsar('Cambiar la orden OS-15');
    expect(titulares()).toEqual(['Todavía no', 'Ana Ruiz']);
    await pulsar('Cambiar la orden OS-16');
    expect(titulares()).toEqual(['Todavía no', 'Ana Ruiz', 'Luis Soto']);
    expect(screen.queryByText(/Cuando asignes a quien la atienda/)).toBeNull();
    await pulsar('Cancelar');
    await pulsar('Agregar una orden');
    expect(titulares()).toEqual(['Todavía no', 'Ana Ruiz']);
  });
});

describe('los usuarios', () => {
  const YO = cuenta({ id: 1, nombre: 'Ada Admin', correo: 'ana@infmen.test', rol: 'Administrador', colegiatura: null });

  test('la lista dice quién puede entrar y qué hace', async () => {
    await abrir('/usuarios', { 'GET usuarios': [...CUENTAS, cuenta({ id: 30, nombre: 'Se Fue', correo: 'fue@infmen.test', activo: false })] });
    expect(screen.getByRole('heading', { name: '3 personas pueden entrar' })).toBeVisible();
    expect(filas()).toEqual(['Ana Ruizana@infmen.testMedicina ocupacional', 'Luis Sotoluis@infmen.testMedicina ocupacional', 'Carla Mendozacarla@infmen.testSupervisión', 'Se Fuefue@infmen.testSin acceso']);
  });

  test('crea un médico con su colegiatura y una clave inicial', async () => {
    const pedidos = await abrir('/usuarios', { 'GET usuarios': [YO], 'POST usuarios': cuenta() });
    expect(screen.getByRole('heading', { name: '1 persona puede entrar' })).toBeVisible();
    await pulsar('Crear un usuario');
    await escribir('Nombre', 'Ana Ruiz');
    await escribir('Correo', 'ana@infmen.test');
    await escribir('Colegiatura (opcional)', 'CMP-1');
    await escribir(/^Clave inicial/, 'clave-inicial-larga');
    await pulsar('Crear');
    expect(await screen.findByRole('heading', { name: '2 personas pueden entrar' })).toBeVisible();
    expect(screen.queryByLabelText('Nombre')).toBeNull();
    expect(pedidos).toEqual([['POST usuarios', { rol: 'Medico', nombre: 'Ana Ruiz', correo: 'ana@infmen.test', colegiatura: 'CMP-1', clave: 'clave-inicial-larga' }]]);
  });

  test('la colegiatura solo se pide a quien es médico, y cambiar de rol no borra lo escrito', async () => {
    await abrir('/usuarios', { 'GET usuarios': [YO] });
    await pulsar('Crear un usuario');
    await escribir('Nombre', 'Carla');
    await userEvent.selectOptions(screen.getByLabelText('Qué hará'), 'Supervisión');
    expect(screen.queryByLabelText(/Colegiatura/)).toBeNull();
    expect(screen.getByLabelText('Nombre')).toHaveValue('Carla');
  });

  test('corrige los datos de alguien', async () => {
    const pedidos = await abrir('/usuarios', { 'GET usuarios': CUENTAS, 'PUT usuarios/20': cuenta({ nombre: 'Ana Ruiz Vega' }) });
    await pulsar(/^Ana Ruiz/);
    expect(screen.getByRole('button', { name: /^Ana Ruiz/ })).toHaveAttribute('aria-expanded', 'true');
    expect(screen.getByRole('button', { name: /^Luis Soto/ })).toHaveAttribute('aria-expanded', 'false');
    expect(screen.getByLabelText('Nombre')).toHaveValue('Ana Ruiz');
    await escribir('Nombre', 'Ana Ruiz Vega');
    await pulsar('Guardar los cambios');
    expect(await screen.findByText('Guardado.')).toBeVisible();
    expect(screen.getByRole('button', { name: /^Ana Ruiz Vega/ })).toBeVisible();
    expect(pedidos).toEqual([['PUT usuarios/20', { nombre: 'Ana Ruiz Vega', correo: 'ana@infmen.test', colegiatura: 'CMP-1', activo: true }]]);
  });

  test('se cierra lo que se abrió', async () => {
    await abrir('/usuarios', { 'GET usuarios': CUENTAS });
    await pulsar('Crear un usuario');
    await pulsar('Cancelar');
    expect(boton('Crear un usuario')).toBeVisible();
    await pulsar(/^Ana Ruiz/);
    await pulsar(/^Ana Ruiz/);
    expect(screen.queryByLabelText('Nombre')).toBeNull();
  });

  test('si no se puede devolver el acceso, dice por qué', async () => {
    await abrir('/usuarios', { 'GET usuarios': [YO, cuenta({ activo: false })], 'PUT usuarios/20': new Rechazo(409, 'Alguien lo cambió a la vez.') });
    await pulsar(/^Ana Ruiz/);
    expect(screen.queryByRole('alert')).toBeNull();
    await pulsar('Devolver el acceso');
    expect(await screen.findByRole('alert')).toHaveTextContent('Alguien lo cambió a la vez.');
  });

  test('pone una clave nueva', async () => {
    const pedidos = await abrir('/usuarios', { 'GET usuarios': CUENTAS, 'PUT usuarios/22/clave': null });
    await pulsar(/^Carla/);
    expect(screen.queryByLabelText(/Colegiatura/)).toBeNull();
    await pulsar('Poner una clave nueva');
    await escribir(/^Clave nueva/, 'otra-clave-larga');
    await pulsar('Cambiar la clave');
    expect(await screen.findByText('Listo. Dale la clave nueva a Carla Mendoza.')).toBeVisible();
    expect(pedidos).toEqual([['PUT usuarios/22/clave', { clave: 'otra-clave-larga' }]]);
  });

  test('quita el acceso tras confirmar, y lo devuelve', async () => {
    const pedidos = await abrir('/usuarios', { 'GET usuarios': CUENTAS, 'PUT usuarios/21': ({ activo }: { activo: boolean }) => cuenta({ ...LUIS, correo: 'luis@infmen.test', colegiatura: null, activo }) });
    await pulsar(/^Luis Soto/);
    await pulsar('Quitar el acceso');
    await pulsar('Sí, quitar el acceso');
    expect(await screen.findByRole('heading', { name: '2 personas pueden entrar' })).toBeVisible();
    await pulsar('Devolver el acceso');
    expect(await screen.findByRole('heading', { name: '3 personas pueden entrar' })).toBeVisible();
    expect(pedidos.map(([, datos]) => datos)).toEqual([false, true].map((activo) => ({ nombre: 'Luis Soto', correo: 'luis@infmen.test', colegiatura: null, activo })));
  });

  test('nadie se quita el acceso a sí mismo', async () => {
    await abrir('/usuarios', { 'GET usuarios': [YO] });
    await pulsar(/^Ada Admin/);
    expect(boton('Guardar los cambios')).toBeVisible();
    expect(screen.queryByRole('button', { name: 'Quitar el acceso' })).toBeNull();
  });
});

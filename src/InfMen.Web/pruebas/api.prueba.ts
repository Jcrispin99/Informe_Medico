import { afterEach, describe, expect, test, vi } from 'vitest';
import { crearApi, ErrorApi } from '../src/api';

const responder = (estado: number, cuerpo: unknown = null) => vi.spyOn(globalThis, 'fetch').mockResolvedValue(new Response(cuerpo === null ? null : JSON.stringify(cuerpo), { status: estado }));
const fallo = async (promesa: Promise<unknown>) => { try { await promesa; } catch (e) { return e as ErrorApi; } throw new Error('no falló'); };

describe('los pedidos a la API', () => {
  afterEach(() => { vi.unstubAllEnvs(); });

  test('van a la carpeta donde se publicaron las pantallas', async () => {
    vi.stubEnv('BASE_URL', '/informes-medicos/');
    const fetch = responder(204);
    await crearApi().leer('catalogo');
    expect(fetch).toHaveBeenCalledWith('/informes-medicos/api/catalogo', { method: 'GET', headers: {} });
  });

  test('mandan la sesión y los datos como JSON', async () => {
    const fetch = responder(200, { id: 7 });
    expect(await crearApi('mi-token').mandar('PUT', 'entregas/7/valores', { valores: [] })).toEqual({ id: 7 });
    expect(fetch).toHaveBeenCalledWith('/api/entregas/7/valores', { method: 'PUT', body: '{"valores":[]}', headers: { Authorization: 'Bearer mi-token', 'Content-Type': 'application/json' } });
  });

  test('sin sesión no mandan la cabecera, y una respuesta vacía no es un error', async () => {
    const fetch = responder(204);
    expect(await crearApi().leer('catalogo')).toBeUndefined();
    expect(fetch).toHaveBeenCalledWith('/api/catalogo', { method: 'GET', headers: {} });
  });

  test.each([400, 409])('un %i muestra el motivo que da la API', async (estado) => {
    responder(estado, { title: 'Falta 1 indicador: 0.1.' });
    expect(await fallo(crearApi('t').leer('x'))).toMatchObject({ estado, message: 'Falta 1 indicador: 0.1.' });
  });

  test.each([[403, 'No tienes permiso para hacer esto.'], [404, 'No se encontró. Puede que ya no tengas acceso.'], [429, 'Demasiados intentos. Espera un minuto y vuelve a probar.'], [500, 'Algo falló en el sistema. Inténtalo de nuevo.'], [502, 'Algo falló en el sistema. Inténtalo de nuevo.']])(
    'un %i se explica en español', async (estado, mensaje) => {
      responder(estado, { title: 'Some English title' });
      expect((await fallo(crearApi('t').leer('x'))).message).toBe(mensaje);
    });

  test('sin red lo dice, y no parece un error del sistema', async () => {
    vi.spyOn(globalThis, 'fetch').mockRejectedValue(new TypeError('Failed to fetch'));
    expect(await fallo(crearApi('t').leer('x'))).toMatchObject({ estado: 0, message: 'No hay conexión con el sistema.' });
  });

  test('si la sesión venció, avisa para volver a entrar', async () => {
    responder(401, {});
    const alVencer = vi.fn();
    expect((await fallo(crearApi('t', alVencer).leer('x'))).message).toBe('Tu sesión terminó. Vuelve a entrar.');
    expect(alVencer).toHaveBeenCalledOnce();
  });

  test('una clave incorrecta no es una sesión vencida', async () => {
    responder(401, { title: 'Correo o clave incorrectos.' });
    expect((await fallo(crearApi().mandar('POST', 'sesion', {}))).message).toBe('Correo o clave incorrectos.');
  });

  test('el logo llega como imagen, o nada si la empresa no tiene', async () => {
    responder(200, 'png');
    expect((await crearApi('t').imagen('empresas/1/logo'))?.size).toBe(5);
    responder(404);
    expect(await crearApi('t').imagen('empresas/1/logo')).toBeNull();
  });

  test('si el logo no llega por otra razón, no se da por inexistente', async () => {
    responder(500);
    expect((await fallo(crearApi('t').imagen('empresas/1/logo'))).estado).toBe(500);
  });

  test('un error sin cuerpo también se explica', async () => {
    responder(400);
    expect((await fallo(crearApi('t').leer('x'))).message).toBe('Algo falló en el sistema. Inténtalo de nuevo.');
  });
});

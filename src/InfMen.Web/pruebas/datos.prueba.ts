import { act, renderHook, waitFor } from '@testing-library/react';
import { describe, expect, test, vi } from 'vitest';
import { type Api, ErrorApi } from '../src/api';
import { leerCatalogo, leerLogo } from '../src/recursos';
import { ir, useRuta } from '../src/ruta';
import { mensajeDe, useAccion, useDatos } from '../src/useDatos';

/** Una respuesta que llega cuando la prueba quiere. */
function espera() {
  let llega = (_: string) => {};
  return { promesa: new Promise<string>((listo) => { llega = listo; }), llega: (dato: string) => act(async () => llega(dato)) };
}

describe('pedir datos para una pantalla', () => {
  test('empieza sin datos ni error, y los muestra al llegar', async () => {
    const { promesa, llega } = espera();
    const { result } = renderHook(() => useDatos(() => promesa, []));
    expect(result.current).toMatchObject({ datos: null, error: '' });
    await llega('listo');
    expect(result.current).toMatchObject({ datos: 'listo', error: '' });
  });

  test('una respuesta vieja que llega tarde no pisa a la nueva', async () => {
    const [octubre, noviembre] = [espera(), espera()];
    const { result, rerender } = renderHook(({ mes }) => useDatos(() => (mes === 10 ? octubre : noviembre).promesa, [mes]), { initialProps: { mes: 10 } });
    rerender({ mes: 11 });
    await noviembre.llega('noviembre');
    await octubre.llega('octubre');
    expect(result.current.datos).toBe('noviembre');
  });

  test('un fallo viejo que llega tarde tampoco', async () => {
    let fallar = (_: Error) => {};
    const viejo = new Promise<string>((_, no) => { fallar = no; });
    const { result, rerender } = renderHook(({ mes }) => useDatos(() => (mes === 10 ? viejo : Promise.resolve('noviembre')), [mes]), { initialProps: { mes: 10 } });
    rerender({ mes: 11 });
    await act(async () => fallar(new ErrorApi(500, 'Falló')));
    expect(result.current).toMatchObject({ datos: 'noviembre', error: '' });
  });

  test('tras un error se puede pedir otra vez, las veces que haga falta', async () => {
    const pedir = vi.fn().mockRejectedValueOnce(new ErrorApi(0, 'Sin conexión')).mockRejectedValueOnce(new ErrorApi(500, 'Falló')).mockResolvedValue('listo');
    const { result } = renderHook(() => useDatos(pedir, []));
    await waitFor(() => expect(result.current.error).toBe('Sin conexión'));
    act(() => result.current.recargar());
    await waitFor(() => expect(result.current.error).toBe('Falló'));
    act(() => result.current.recargar());
    await waitFor(() => expect(result.current).toMatchObject({ datos: 'listo', error: '' }));
  });

  test('un error de programación no se disfraza de mensaje', () => {
    expect(() => mensajeDe(new TypeError('x is undefined'))).toThrow(TypeError);
  });
});

describe('un cambio pedido con un botón', () => {
  test('está ocupado solo mientras dura', async () => {
    const { promesa, llega } = espera();
    const { result } = renderHook(useAccion);
    expect(result.current).toMatchObject({ ocupado: false, error: '' });
    let bien: Promise<boolean> | undefined;
    act(() => { bien = result.current.hacer(async () => { await promesa; }); });
    expect(result.current.ocupado).toBe(true);
    await llega('listo');
    expect(result.current.ocupado).toBe(false);
    expect(await bien).toBe(true);
  });

  test('un error queda a la vista hasta que sale bien o se olvida', async () => {
    const { result } = renderHook(useAccion);
    const fallar = () => act(async () => { expect(await result.current.hacer(() => Promise.reject(new ErrorApi(409, 'Repetido')))).toBe(false); });
    await fallar();
    expect(result.current).toMatchObject({ ocupado: false, error: 'Repetido' });
    await act(async () => { await result.current.hacer(async () => {}); });
    expect(result.current.error).toBe('');
    await fallar();
    act(() => result.current.olvidarError());
    expect(result.current.error).toBe('');
  });
});

describe('lo que no cambia en la sesión', () => {
  test('se pide una sola vez por sesión', async () => {
    const leer = vi.fn().mockResolvedValue([]);
    const api = { leer } as unknown as Api;
    await Promise.all([leerCatalogo(api), leerCatalogo(api)]);
    await leerCatalogo(api);
    expect(leer.mock.calls).toEqual([['catalogo']]);
    await leerCatalogo({ leer } as unknown as Api);
    expect(leer).toHaveBeenCalledTimes(2);
  });

  test('si falla, se vuelve a pedir la próxima vez', async () => {
    const leer = vi.fn().mockRejectedValueOnce(new ErrorApi(0, 'Sin conexión')).mockResolvedValue([]);
    const api = { leer } as unknown as Api;
    await expect(leerCatalogo(api)).rejects.toThrow('Sin conexión');
    expect(await leerCatalogo(api)).toEqual([]);
  });

  test('cada empresa tiene su logo, o ninguno', async () => {
    URL.createObjectURL = vi.fn((blob: Blob) => `blob:${blob.size}`) as typeof URL.createObjectURL;
    const imagen = vi.fn(async (ruta: string) => (ruta === 'empresas/1/logo' ? new Blob(['png']) : null));
    const api = { imagen } as unknown as Api;
    expect([await leerLogo(api, '1'), await leerLogo(api, '2'), await leerLogo(api, '1')]).toEqual(['blob:3', null, 'blob:3']);
    expect(imagen).toHaveBeenCalledTimes(2);
  });
});

describe('la dirección de la pantalla', () => {
  test('dice qué mostrar, y cambia sola', async () => {
    const { result } = renderHook(useRuta);
    expect(result.current).toEqual(['']);
    await act(async () => { ir('entrega', 12); await new Promise((listo) => addEventListener('hashchange', listo, { once: true })); });
    expect(result.current).toEqual(['entrega', '12']);
  });

  test('deja de escuchar al cerrarse', () => {
    const quitar = vi.spyOn(globalThis, 'removeEventListener');
    renderHook(useRuta).unmount();
    expect(quitar).toHaveBeenCalledWith('hashchange', expect.any(Function));
  });
});

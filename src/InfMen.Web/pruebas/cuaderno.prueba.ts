import { afterEach, beforeEach, describe, expect, test, vi } from 'vitest';
import { type Api, ErrorApi } from '../src/api';
import { Cuaderno } from '../src/cuaderno';
import type { Entrega } from '../src/tipos';

const ENTREGA = { id: 7, estado: 'Borrador', valores: [], avisos: [] } as unknown as Entrega;
const con = (cantidad: string) => ({ cantidad, detalle: '' });
const abrir = () => {
  const mandar = vi.fn().mockResolvedValue({ ...ENTREGA, llenos: 1 });
  return { mandar, cuaderno: new Cuaderno({ mandar } as unknown as Api, ENTREGA) };
};
const guardado = (mandar: ReturnType<typeof vi.fn>) => mandar.mock.calls.map(([, ruta, datos]) => [ruta, datos.valores?.map((v: { codigo: string; cantidad: number }) => `${v.codigo}=${v.cantidad}`).join(' ') ?? datos]);

describe('el guardado automático', () => {
  beforeEach(() => { vi.useFakeTimers(); });
  afterEach(() => { vi.useRealTimers(); });

  test('espera a que termine de escribir y guarda una sola vez', async () => {
    const { mandar, cuaderno } = abrir();
    cuaderno.escribir('1.1.1', con('1'));
    await vi.advanceTimersByTimeAsync(1000);
    cuaderno.escribir('1.1.1', con('12'));
    cuaderno.escribir('1.1.2', con('3'));
    await vi.advanceTimersByTimeAsync(1499);
    expect(mandar).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(1);
    expect(guardado(mandar)).toEqual([['entregas/7/valores', '1.1.1=12 1.1.2=3']]);
    expect(cuaderno.leer()).toMatchObject({ escritos: {}, entrega: { llenos: 1 }, guardadoEl: new Date(), error: null });
    expect(cuaderno.pendiente).toBe(false);
  });

  test('lo que se escribe mientras guarda se manda después, nunca a la vez', async () => {
    const { mandar, cuaderno } = abrir();
    let responder = (_: unknown) => {};
    mandar.mockReturnValueOnce(new Promise((listo) => { responder = listo; }));
    cuaderno.escribir('a', con('1'));
    const primera = cuaderno.guardar();
    cuaderno.escribir('a', con('2'));
    expect(cuaderno.guardar()).toBe(primera);
    expect(mandar).toHaveBeenCalledTimes(1);
    responder(ENTREGA);
    expect(await primera).toBe(true);
    expect(guardado(mandar)).toEqual([['entregas/7/valores', 'a=1'], ['entregas/7/valores', 'a=2']]);
  });

  test('lo mal escrito queda en pantalla y no frena lo demás', async () => {
    const { mandar, cuaderno } = abrir();
    cuaderno.escribir('a', con('1.5'));
    cuaderno.escribir('b', con('2'));
    expect(await cuaderno.guardar()).toBe(true);
    expect(guardado(mandar)).toEqual([['entregas/7/valores', 'b=2']]);
    expect(cuaderno.leer().escritos).toEqual({ a: con('1.5') });
    expect(cuaderno.pendiente).toBe(true);
  });

  test.each([0, 409, 500, 503])('si falla con %i, conserva lo escrito, lo dice y vuelve a probar solo', async (estado) => {
    const { mandar, cuaderno } = abrir();
    mandar.mockRejectedValueOnce(new ErrorApi(estado, 'No se pudo'));
    cuaderno.escribir('a', con('1'));
    expect(await cuaderno.guardar()).toBe(false);
    expect(cuaderno.leer()).toMatchObject({ error: 'No se pudo', escritos: { a: con('1') } });
    await vi.advanceTimersByTimeAsync(10_000);
    expect(mandar).toHaveBeenCalledTimes(2);
    expect(cuaderno.leer()).toMatchObject({ error: null, escritos: {} });
  });

  test('si la API lo rechaza por una regla, insistir no sirve', async () => {
    const { mandar, cuaderno } = abrir();
    mandar.mockRejectedValueOnce(new ErrorApi(400, 'Esta entrega ya fue enviada.'));
    cuaderno.escribir('a', con('1'));
    await cuaderno.guardar();
    await vi.advanceTimersByTimeAsync(60_000);
    expect(mandar).toHaveBeenCalledTimes(1);
  });

  test('un error de programación no se disfraza de problema de red', async () => {
    const { mandar, cuaderno } = abrir();
    mandar.mockRejectedValueOnce(new TypeError('x'));
    cuaderno.escribir('a', con('1'));
    await expect(cuaderno.guardar()).rejects.toThrow('x');
  });
});

describe('las acciones sobre la entrega', () => {
  test('sin actividad guarda primero lo pendiente', async () => {
    const { mandar, cuaderno } = abrir();
    cuaderno.escribir('a', con('1'));
    await cuaderno.sinActividad(3);
    expect(guardado(mandar)).toEqual([['entregas/7/valores', 'a=1'], ['entregas/7/sin-actividad', { seccion: 3 }]]);
  });

  test('enviar manda una explicación por cada aviso vigente: la nueva o la que ya tenía', async () => {
    const aviso = (regla: string, explicacion: string | null) => ({ regla, mensaje: '', codigos: [], explicacion });
    const mandar = vi.fn().mockResolvedValue({ ...ENTREGA, estado: 'Enviada' });
    const cuaderno = new Cuaderno({ mandar } as unknown as Api, { ...ENTREGA, avisos: [aviso('A1', 'vieja'), aviso('A2', 'igual'), aviso('A3', null)] });
    cuaderno.explicar('A1', 'nueva');
    cuaderno.explicar('A9', 'ya no viene al caso');
    await cuaderno.enviar();
    expect(mandar).toHaveBeenCalledExactlyOnceWith('POST', 'entregas/7/enviar', { explicaciones: { A1: 'nueva', A2: 'igual', A3: '' } });
    expect(cuaderno.leer()).toMatchObject({ ocupado: false, entrega: { estado: 'Enviada' } });
  });

  test('si no se pudo guardar, no envía', async () => {
    const { mandar, cuaderno } = abrir();
    mandar.mockRejectedValueOnce(new ErrorApi(400, 'No'));
    cuaderno.escribir('a', con('1'));
    await cuaderno.enviar();
    expect(mandar).toHaveBeenCalledTimes(1);
    expect(cuaderno.leer()).toMatchObject({ error: 'No', ocupado: false });
  });

  test('dos clics en enviar mandan un solo pedido', async () => {
    const { mandar, cuaderno } = abrir();
    await Promise.all([cuaderno.enviar(), cuaderno.enviar()]);
    expect(mandar).toHaveBeenCalledTimes(1);
  });
});

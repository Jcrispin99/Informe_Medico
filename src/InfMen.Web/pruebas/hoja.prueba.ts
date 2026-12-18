import { describe, expect, test } from 'vitest';
import { armarHoja, enFrase, esEntero, listos, loQueFalta, llenos, paraGuardar, trasGuardar } from '../src/hoja';
import type { AvisoDeEntrega, Seccion, Valor } from '../src/tipos';

const indicador = (codigo: string, pideDetalle = false) => ({ codigo, nombre: 'Indicador ' + codigo, unidad: 'casos', llena: 'CadaMedico' as const, pideDetalle, queContar: 'Los del mes' });
const CATALOGO: Seccion[] = [
  { numero: 0, nombre: 'Datos generales', indicadores: [indicador('0.2')] },
  { numero: 1, nombre: 'Exámenes', indicadores: [indicador('1.3.1'), indicador('1.3.2')] },
  { numero: 2, nombre: 'Vigilancia', indicadores: [indicador('2.7.1', true)] },
];
const valor = (codigo: string, cantidad: number | null, detalle: string | null = null): Valor => ({ codigo, cantidad, detalle, mesAnterior: 4 });
const armar = (valores: Valor[], escritos = {}, avisos: AvisoDeEntrega[] = []) => armarHoja(CATALOGO, { valores, avisos }, escritos);

test('nombra los indicadores en una frase', () => {
  expect(enFrase('Mira', ['Descansos'])).toBe('Mira «Descansos».');
  expect(enFrase('Mira', ['Descansos', 'Accidentes'])).toBe('Mira «Descansos» y «Accidentes».');
  expect(enFrase('Mira', [])).toBe('');
});

describe('la hoja del médico', () => {
  test('muestra solo las secciones con indicadores que le tocan', () => {
    const hoja = armar([valor('1.3.2', 3)]);
    expect(hoja.map((s) => s.nombre)).toEqual(['Exámenes']);
    expect(hoja[0]?.filas).toEqual([
      { codigo: '1.3.2', nombre: 'Indicador 1.3.2', queContar: 'Los del mes', cantidad: '3', detalle: '', llevaDetalle: false, mesAnterior: 4, falta: null, aviso: null },
    ]);
  });

  test('0 y vacío son distintos', () => {
    const [seccion] = armar([valor('1.3.1', 0), valor('1.3.2', null)]);
    expect(seccion?.filas.map((f) => [f.cantidad, f.falta])).toEqual([['0', null], ['', 'cantidad']]);
    expect(seccion?.faltan).toBe(1);
  });

  test('lo recién escrito manda sobre lo guardado', () => {
    const hoja = armar([valor('0.2', 10), valor('1.3.1', null)], { '0.2': { cantidad: '', detalle: '' }, '1.3.1': { cantidad: '7', detalle: '' } });
    expect(hoja.flatMap((s) => s.filas).map((f) => f.cantidad)).toEqual(['', '7']);
    expect(llenos(hoja)).toBe(1);
  });

  test.each([['', false, 'cantidad'], ['0', false, null], ['2', true, 'detalle'], ['1.5', false, 'formato']])('con cantidad «%s» pide detalle: %s', (cantidad, llevaDetalle, falta) => {
    const fila = armar([valor('2.7.1', null)], { '2.7.1': { cantidad, detalle: '  ' } })[0]?.filas[0];
    expect([fila?.llevaDetalle, fila?.falta]).toEqual([llevaDetalle, falta]);
  });

  test('un aviso sale una sola vez, en su primer indicador que le toca a este médico', () => {
    const aviso = { regla: 'A1', mensaje: 'No cuadra', codigos: ['9.9', '1.3.2', '0.2'], explicacion: null };
    const hoja = armar([valor('0.2', 1), valor('1.3.1', 1), valor('1.3.2', 2)], {}, [aviso]);
    expect(hoja.flatMap((s) => s.filas).map((f) => f.aviso)).toEqual([null, null, { ...aviso, tambien: ['Indicador 0.2'] }]);
    expect(hoja.map((s) => s.conAviso)).toEqual([false, true]);
  });
});

describe('lo que falta para enviar', () => {
  const aviso = { regla: 'A1', mensaje: 'No cuadra', codigos: ['1.3.2'], explicacion: null };

  test('primero lo vacío, y dice dónde está', () => {
    expect(loQueFalta(armar([valor('0.2', 1), valor('1.3.1', null), valor('1.3.2', null)]), {})).toEqual({ texto: 'Faltan 2 datos por llenar.', seccion: 1 });
    expect(loQueFalta(armar([valor('0.2', null)]), {})).toEqual({ texto: 'Falta 1 dato por llenar.', seccion: 0 });
  });

  test('después, los avisos sin explicar', () => {
    const hoja = armar([valor('0.2', 1), valor('1.3.2', 2)], {}, [aviso]);
    expect(loQueFalta(hoja, {})).toEqual({ texto: 'Hay 1 número que no cuadra: corrígelo o explica por qué está bien.', seccion: 1 });
    expect(loQueFalta(hoja, { A1: '  ' })?.seccion).toBe(1);
    expect(loQueFalta(hoja, { A1: 'Se citó a cesados de octubre' })).toBeNull();
  });

  test('varios avisos se cuentan juntos', () =>
    expect(loQueFalta(armar([valor('1.3.1', 1), valor('1.3.2', 2)], {}, [aviso, { ...aviso, regla: 'A2', codigos: ['1.3.1'] }]), {})?.texto).toMatch(/^Hay 2 números que no cuadran/));

  test('vale la explicación que ya estaba guardada', () =>
    expect(loQueFalta(armar([valor('1.3.2', 2)], {}, [{ ...aviso, explicacion: 'Ya dicho' }]), {})).toBeNull());
});

describe('lo que se guarda', () => {
  test('el detalle solo viaja con una cantidad mayor a cero', () =>
    expect(paraGuardar({ a: { cantidad: '2', detalle: ' Ruido ' }, b: { cantidad: '0', detalle: 'x' }, c: { cantidad: ' ', detalle: 'x' }, d: { cantidad: ' 1', detalle: ' ' } })).toEqual([
      { codigo: 'a', cantidad: 2, detalle: 'Ruido' }, { codigo: 'b', cantidad: 0, detalle: null }, { codigo: 'c', cantidad: null, detalle: null }, { codigo: 'd', cantidad: 1, detalle: null },
    ]));

  test('lo que cambió mientras se guardaba sigue pendiente', () => {
    const enviados = { a: { cantidad: '1', detalle: '' }, b: { cantidad: '2', detalle: '' } };
    expect(trasGuardar({ ...enviados, b: { cantidad: '25', detalle: '' } }, enviados)).toEqual({ b: { cantidad: '25', detalle: '' } });
  });

  test.each([['0', true], ['007', true], [' 3 ', true], ['1000000', true], ['', false], ['1000001', false], ['-1', false], ['1.5', false], ['1,5', false], ['2e3', false]])('«%s» es un entero válido: %s', (texto, si) =>
    expect(esEntero(texto)).toBe(si));

  test('lo mal escrito no se guarda; borrar un campo, sí', () => {
    const bien = { b: { cantidad: '', detalle: '' }, c: { cantidad: ' 3 ', detalle: '' } };
    expect(listos({ a: { cantidad: '1.5', detalle: '' }, ...bien })).toEqual(bien);
  });
});

import { expect, test } from 'vitest';
import { dia, mesActual, mesLargo, mesPorReportar, momento, moverMes, nombreDeMes, rango, vencio, vigente } from '../src/fechas';

test('escribe los meses como se dicen en Perú', () => {
  const anio = Array.from({ length: 12 }, (_, i) => nombreDeMes(`2026-${String(i + 1).padStart(2, '0')}`));
  expect(anio.join(' ')).toBe('enero febrero marzo abril mayo junio julio agosto setiembre octubre noviembre diciembre');
  expect(mesLargo('2026-11')).toBe('noviembre de 2026');
  expect(dia('2026-12-05')).toBe('5 de diciembre');
});

test.each([['2026-12', 1, '2027-01'], ['2026-01', -1, '2025-12'], ['2026-06', 1, '2026-07'], ['2026-06', -5, '2026-01']])(
  'desde %s, mover %i da %s', (mes, cuanto, esperado) => expect(moverMes(mes, cuanto)).toBe(esperado));

test('la hora es la de Perú, esté donde esté la computadora', () => {
  expect(momento('2026-12-01T03:05:00Z')).toBe('30 de noviembre, 22:05');
});

test('el mes por reportar es el último que terminó en Perú', () => {
  expect(mesPorReportar(new Date('2026-12-01T04:59:00Z'))).toBe('2026-10');
  expect(mesPorReportar(new Date('2026-12-01T05:00:00Z'))).toBe('2026-11');
});

test('el mes actual empieza a medianoche en Perú', () => {
  expect(mesActual(new Date('2027-01-01T04:59:00Z'))).toBe('2026-12');
  expect(mesActual(new Date('2027-01-01T05:00:00Z'))).toBe('2027-01');
});

test('el plazo vence al terminar el último día', () => {
  expect(vencio('2026-12-05', new Date('2026-12-06T04:59:00Z'))).toBe(false);
  expect(vencio('2026-12-05', new Date('2026-12-06T05:00:00Z'))).toBe(true);
});

test.each<[string | null, string | null, string]>([
  ['2026-01-01', '2026-06-30', 'Del 1 de enero de 2026 al 30 de junio de 2026'], ['2026-01-01', null, 'Desde el 1 de enero de 2026'],
  [null, '2026-06-30', 'Hasta el 30 de junio de 2026'], [null, null, 'Sin límite de fechas'],
])('del %s al %s se lee «%s»', (desde, hasta, esperado) => expect(rango(desde, hasta)).toBe(esperado));

test.each<[string | null, string | null, boolean]>([
  ['2026-12-01', null, true], ['2026-12-18', '2026-12-18', true], ['2026-12-19', null, false], ['2026-01-01', '2026-12-17', false],
  [null, null, true], [null, '2026-12-18', true], [null, '2026-12-17', false],
])('del %s al %s, el 18 de diciembre está vigente: %s', (desde, hasta, esperado) =>
  expect(vigente(desde, hasta, new Date('2026-12-18T12:00:00Z'))).toBe(esperado));

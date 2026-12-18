import { expect, test } from 'vitest';
import { dia, mesLargo, mesPorReportar, momento, moverMes, nombreDeMes, vencio } from '../src/fechas';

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

test('el plazo vence al terminar el último día', () => {
  expect(vencio('2026-12-05', new Date('2026-12-06T04:59:00Z'))).toBe(false);
  expect(vencio('2026-12-05', new Date('2026-12-06T05:00:00Z'))).toBe(true);
});

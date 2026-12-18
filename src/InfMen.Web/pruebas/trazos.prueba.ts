import { expect, test } from 'vitest';
import { centro, tramo } from '../src/anillo';

test('un tramo entero empieza arriba y deja un hueco con el siguiente', () => {
  expect(tramo(0, 4)).toBe('M245.1 44.1A196 196 0 0 1 435.9 234.9');
  expect(tramo(1, 4)).toBe('M435.9 245.1A196 196 0 0 1 245.1 435.9');
});

test('la parte llena cubre solo su proporción, y nada si está en cero', () => {
  expect(tramo(0, 4, 0)).toBe('');
  expect(tramo(0, 2, 0.5)).toMatch(/^M245.1 44.1A196 196 0 0 1 /);
});

test('con un solo tramo da casi toda la vuelta por el lado largo', () => expect(tramo(0, 1)).toContain(' 0 1 1 '));

test('con muchos tramos el hueco se achica para que no desaparezcan', () => {
  const [, desde = '', hasta = ''] = /^M([\d.]+) .* ([\d.]+) [\d.]+$/.exec(tramo(0, 120)) ?? [];
  expect(Number(hasta) - Number(desde)).toBeGreaterThan(5);
});

test('el dibujo queda al centro de su tramo', () => {
  const { x, y } = centro(0, 4, 20);
  expect(x).toBeCloseTo(240 + 196 * Math.SQRT1_2 - 10);
  expect(y).toBeCloseTo(240 - 196 * Math.SQRT1_2 - 10);
});

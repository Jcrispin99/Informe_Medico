import { expect, test } from 'vitest';
import { centro, repartir, tramo } from '../src/trazos';

const iguales = (n: number) => repartir(Array(n).fill(1));

test('la vuelta se reparte según lo que pesa cada uno', () => {
  expect(repartir([1, 2, 0, 1])).toEqual([{ desde: 0, ancho: 90 }, { desde: 90, ancho: 180 }, { desde: 270, ancho: 0 }, { desde: 270, ancho: 90 }]);
  expect(repartir([])).toEqual([]);
});

test('si nada pesa, nadie ocupa sitio', () => {
  expect(repartir([0, 0])).toEqual([{ desde: 0, ancho: 0 }, { desde: 0, ancho: 0 }]);
  expect(tramo({ desde: 0, ancho: 0 })).toBe('');
});

test('un tramo entero empieza arriba y deja un hueco con el siguiente', () => {
  const [primero, segundo] = iguales(4);
  expect(tramo(primero!)).toBe('M245.1 44.1A196 196 0 0 1 435.9 234.9');
  expect(tramo(segundo!)).toBe('M435.9 245.1A196 196 0 0 1 245.1 435.9');
});

test('la parte llena cubre solo su proporción, y nada si está en cero', () => {
  expect(tramo(iguales(4)[0]!, 0)).toBe('');
  expect(tramo(iguales(2)[0]!, 0.5)).toMatch(/^M245.1 44.1A196 196 0 0 1 /);
});

test('con un solo tramo da casi toda la vuelta por el lado largo', () => expect(tramo(iguales(1)[0]!)).toContain(' 0 1 1 '));

test('en un tramo pequeño el hueco se achica para que no desaparezca', () => {
  const [, desde = '', hasta = ''] = /^M([\d.]+) .* ([\d.]+) [\d.]+$/.exec(tramo({ desde: 0, ancho: 3 })) ?? [];
  expect(Number(hasta) - Number(desde)).toBeGreaterThan(5);
});

test('el dibujo queda al centro de su tramo', () => {
  const { x, y } = centro({ desde: 0, ancho: 90 }, 20);
  expect(x).toBeCloseTo(240 + 196 * Math.SQRT1_2 - 10);
  expect(y).toBeCloseTo(240 - 196 * Math.SQRT1_2 - 10);
});

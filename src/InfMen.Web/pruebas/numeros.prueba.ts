import { expect, test } from 'vitest';
import { numero, sumar } from '../src/numeros';

test('lo que nadie llenó no se muestra como cero', () => {
  expect([numero(1208), numero(0), numero(null), numero(undefined)]).toEqual(['1,208', '0', '—', '—']);
});

test('suma lo que hay, y sin nada no inventa un cero', () => {
  expect([sumar([3, null, 4]), sumar([0, null]), sumar([null, null]), sumar([])]).toEqual([7, 0, null, null]);
});

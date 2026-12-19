import { render, screen } from '@testing-library/react';
import { describe, expect, test } from 'vitest';
import { Anillo, type Tramo } from '../src/Anillo';
import { Examenes } from '../src/Examenes';
import { CifrasDelMes, Cronicas, Resultados } from '../src/Graficos';
import { tramo } from '../src/trazos';
import { cifras, meses } from './servidor';

describe('el anillo', () => {
  /** De cada tramo: sus trazos, y la tinta de las letras que lleva encima. */
  const dibujar = (...tramos: Partial<Tramo>[]) => {
    const { container } = render(<Anillo tramos={tramos.map((t, id) => ({ id, tono: 'hielo', letras: `L${id}`, ...t }))}>x</Anillo>);
    return [...container.querySelectorAll('svg > g')].map((g) => ({
      g, trazos: [...g.querySelectorAll(':scope > path')].map((p) => p.getAttribute('class')), largos: [...g.querySelectorAll(':scope > path')].map((p) => p.getAttribute('d')),
      tintas: [...g.querySelectorAll('text')].map((t) => t.getAttribute('class')),
    }));
  };

  test.each([['hielo', 'oscura'], ['ambar', 'oscura'], ['espera', 'clara'], ['apagado', 'clara']] as const)('sobre un tramo %s las letras van en tinta %s', (tono, tinta) => {
    expect(dibujar({ tono }).map(({ trazos, tintas }) => ({ trazos, tintas }))).toEqual([{ trazos: [`tramo ${tono}`], tintas: [`letras ${tinta}`] }]);
  });

  test('a medio llenar, la tinta oscura se recorta justo por donde hay luz', () => {
    const [medio] = dibujar({ parte: 0.5 });
    expect(medio).toMatchObject({ trazos: ['tramo espera', 'tramo hielo'], tintas: ['letras clara', 'letras oscura'], largos: [tramo({ desde: 0, ancho: 360 }), tramo({ desde: 0, ancho: 360 }, 0.5)] });
    const mascara = medio?.g.querySelector('mask');
    expect(mascara?.querySelector('path')?.getAttribute('d')).toBe(medio?.largos[1]);
    expect(medio?.g.querySelector('g')?.getAttribute('mask')).toBe(`url(#${mascara?.id})`);
  });

  test('a medio llenar y sin luz, las letras no se oscurecen', () => {
    expect(dibujar({ tono: 'espera', parte: 0.5 })[0]?.tintas).toEqual(['letras clara']);
  });

  test('cada tramo ocupa según su peso, y sin peso todos ocupan igual', () => {
    expect(dibujar({ peso: 3 }, { peso: 1 }).map((t) => t.largos[0])).toEqual([tramo({ desde: 0, ancho: 270 }), tramo({ desde: 270, ancho: 90 })]);
    expect(dibujar({}, {}).map((t) => t.largos[0])).toEqual([tramo({ desde: 0, ancho: 180 }), tramo({ desde: 180, ancho: 180 })]);
  });

  test('en un tramo muy angosto no pone letras, que no cabrían', () => {
    expect(dibujar({ peso: 14 }, { peso: 346 })[0]?.tintas).toHaveLength(1);
    expect(dibujar({ peso: 13 }, { peso: 347 })[0]?.tintas).toHaveLength(0);
  });
});

describe('los exámenes por mes', () => {
  const barras = () => screen.getAllByRole('button').map((b) => [b.textContent, ...[...b.querySelectorAll<HTMLElement>('.barra')].map((s) => `${s.className} ${s.style.height}`)]);

  test('cada barra mide lo suyo frente al mes más alto, y lo no elegido queda sin luz', () => {
    render(<Examenes de="" meses={meses([null, 20, 40], [null, 5, 40])} />);
    expect(barras()).toEqual([['jun', 'barra 0%'], ['jul', 'barra sin-luz 37.5%', 'barra 12.5%'], ['ago', 'barra 100%']]);
  });

  test('un mes en que no se hizo ninguno es un cero, no un hueco', () => {
    render(<Examenes de="" meses={meses([0])} />);
    expect(barras()).toEqual([['jun', 'barra 0%']]);
    expect(screen.getByRole('status')).toHaveTextContent('0 en junio');
  });

  test.each([['sin meses', []], ['sin datos en ninguno', [null, null]]])('%s no se dibuja', (_, totales) => {
    const { container } = render(<Examenes de="" meses={meses(totales)} />);
    expect(container).toBeEmptyDOMElement();
  });
});

test('si solo se sabe una parte de los exámenes de retiro, la otra queda sin dato', () => {
  render(<CifrasDelMes mes="2026-11" cifras={cifras({ retirosHechos: null })} anterior={cifras({ retirosProgramados: null })} />);
  expect(screen.getByText('Exámenes de retiro hechos').parentElement).toHaveTextContent('Exámenes de retiro hechos— de 4En octubre, 3 de —');
});

test.each([
  [{ aptos: 1, conRestriccion: 0, noAptos: 2 }, ['1 apto', '0 con restricción', '2 no aptos'], [['aptos', '1'], ['no-aptos', '2']]],
  [{ aptos: 2, conRestriccion: 4, noAptos: 1 }, ['2 aptos', '4 con restricción', '1 no apto'], [['aptos', '2'], ['con-restriccion', '4'], ['no-aptos', '1']]],
])('el resultado de los exámenes se reparte por cuántos son: %o', (cuantos, dice, partes) => {
  render(<Resultados resultados={[{ nombre: 'Anuales', ...cuantos }]} />);
  expect(screen.getAllByRole('listitem').map((li) => li.textContent)).toEqual(dice);
  expect([...document.querySelectorAll<HTMLElement>('.reparto span')].map((s) => [s.className, s.style.flexGrow])).toEqual(partes);
});

describe('las enfermedades crónicas', () => {
  const ver = (...valores: (number | null)[]) => {
    render(<Cronicas cronicas={valores.map((valor, i) => ({ nombre: `E${i}`, unidad: '%', valor }))} />);
    return [...document.querySelectorAll('dl > div')].map((d) => [d.textContent, d.querySelector<HTMLElement>('.medida-luz')?.style.width]);
  };
  test('la que nadie llenó va después de la que nadie tiene', () => { expect(ver(null, 0, 0.5, null)).toEqual([['E20.5', '100%'], ['E10.0', '0%'], ['E0—', '0%'], ['E3—', '0%']]); });
  test('si nadie tiene ninguna, no hay barras', () => { expect(ver(0, 0)).toEqual([['E00.0', '0%'], ['E10.0', '0%']]); });
  test('sin ninguna enfermedad en el catálogo, la lista queda vacía', () => { expect(ver()).toEqual([]); });
});

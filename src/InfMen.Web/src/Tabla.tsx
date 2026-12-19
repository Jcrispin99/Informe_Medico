import { numero } from './numeros';
import type { Seccion } from './tipos';

/** De quién es cada columna: un médico en el reporte de una orden, o una orden en el de la empresa. */
export interface Columna { id: number; nombre: string; enlace?: { a: string; dice: string } }
export interface LineaSumada { codigo: string; total: number | null; partes: { columna: number; cantidad: number; nota?: string | null }[] }
type Fila = LineaSumada & { nombre: string };

/** Junta el catálogo con lo que se sumó, por sección. Una sección que ese mes no se llenaba no sale. */
export function porSeccion(catalogo: Seccion[], indicadores: LineaSumada[]) {
  const lineas = new Map(indicadores.map((l) => [l.codigo, l]));
  return catalogo.map((s) => {
    const filas = s.indicadores.flatMap(({ codigo, nombre }) => { const linea = lineas.get(codigo); return linea ? [{ ...linea, nombre }] : []; });
    return { numero: s.numero, nombre: s.nombre, filas, total: filas.length, faltan: filas.filter((f) => f.total === null).length };
  }).filter((s) => s.total > 0);
}

/** Los indicadores de una sección, con lo de cada columna y, si hace falta, la suma. */
export function Tabla({ filas, columnas, conTotal }: { filas: Fila[]; columnas: Columna[]; conTotal: boolean }) {
  return (
    <div className="tabla">
      <table>
        <thead>
          <tr>
            <th scope="col">Indicador</th>
            {columnas.map((c) => <th scope="col" key={c.id}>{c.enlace ? <a href={c.enlace.a} aria-label={c.enlace.dice}>{c.nombre}</a> : c.nombre}</th>)}
            {conTotal && <th scope="col">Total</th>}
          </tr>
        </thead>
        <tbody>
          {filas.map((f) => (
            <tr key={f.codigo}>
              <th scope="row">{f.nombre}{f.partes.filter((p) => p.nota).map((p) => <small key={p.columna}>{p.nota}</small>)}</th>
              {columnas.map((c) => <td key={c.id}>{numero(f.partes.find((p) => p.columna === c.id)?.cantidad)}</td>)}
              {conTotal && <td className="total">{numero(f.total)}</td>}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

import { type ReactNode, useState } from 'react';
import { Anillo } from './Anillo';
import { mesLargo } from './fechas';
import { Logo } from './Logo';
import { Marco } from './Marco';
import { Secciones, tramosDe } from './Secciones';
import type { Calculado, EmpresaBreve, Seccion } from './tipos';

const VACIO = '—';
const numero = (valor: number | null | undefined) => valor?.toLocaleString('es-PE') ?? VACIO;

/** De quién es cada columna: un médico en el reporte de una orden, o una orden en la suma de la empresa. */
export interface Columna { id: number; nombre: string }
export interface LineaSumada { codigo: string; total: number | null; partes: { columna: number; cantidad: number; nota?: string | null }[] }
type Fila = LineaSumada & { nombre: string };

/** Junta el catálogo con lo que se sumó, por sección. */
function porSeccion(catalogo: Seccion[], indicadores: LineaSumada[]) {
  const lineas = new Map(indicadores.map((l) => [l.codigo, l]));
  return catalogo.map((s) => {
    const filas = s.indicadores.flatMap(({ codigo, nombre }) => { const linea = lineas.get(codigo); return linea ? [{ ...linea, nombre }] : []; });
    return { numero: s.numero, nombre: s.nombre, filas, total: filas.length, faltan: filas.filter((f) => f.total === null).length };
  }).filter((s) => s.total > 0);
}

interface Datos {
  catalogo: Seccion[]; empresa: EmpresaBreve; mes: string; estado?: string;
  columnas: Columna[]; indicadores: LineaSumada[]; calculados: Calculado[];
  /** Lo que va entre la tabla y los cálculos. */
  children: ReactNode; pie?: ReactNode;
}

/** Números ya sumados, por sección. Sirve para una orden y para toda la empresa. */
export function Sumado({ catalogo, empresa, mes, estado, columnas, indicadores, calculados, children, pie }: Datos) {
  const [paso, setPaso] = useState(0);
  const secciones = porSeccion(catalogo, indicadores);
  const actual = secciones[paso];
  return (
    <Marco izquierda={(
      <>
        <Anillo tramos={tramosDe(secciones, paso, setPaso)}><span className="numero">{indicadores.filter((l) => l.total !== null).length}</span><span>de {indicadores.length} con datos</span></Anillo>
        <Secciones secciones={secciones} actual={paso} elegir={setPaso} />
      </>
    )}
    >
      <div className="contexto"><Logo empresa={empresa} /><span>{empresa.razonSocial}, {mesLargo(mes)}</span>{estado && <span className="suave">{estado}</span>}</div>
      {actual && <><h1>{actual.nombre}</h1><Tabla filas={actual.filas} columnas={columnas.length > 1 ? columnas : []} /></>}
      {children}
      <h2>Lo que se calcula con estos datos</h2>
      <dl className="calculados">{calculados.map((c) => <div key={c.nombre}><dt>{c.nombre}</dt><dd>{numero(c.valor)}{c.valor !== null && ` ${c.unidad}`}</dd></div>)}</dl>
      {pie}
    </Marco>
  );
}

function Tabla({ filas, columnas }: { filas: Fila[]; columnas: Columna[] }) {
  return (
    <div className="tabla">
      <table>
        <thead><tr><th scope="col">Indicador</th>{columnas.map((c) => <th scope="col" key={c.id}>{c.nombre}</th>)}<th scope="col">Total</th></tr></thead>
        <tbody>
          {filas.map((f) => (
            <tr key={f.codigo}>
              <th scope="row">{f.nombre}{f.partes.filter((p) => p.nota).map((p) => <small key={p.columna}>{p.nota}</small>)}</th>
              {columnas.map((c) => <td key={c.id}>{numero(f.partes.find((p) => p.columna === c.id)?.cantidad)}</td>)}
              <td className="total">{numero(f.total)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

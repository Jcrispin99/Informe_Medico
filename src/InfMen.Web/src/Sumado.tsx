import { type ReactNode, useState } from 'react';
import { Anillo } from './Anillo';
import { mesLargo } from './fechas';
import { Logo } from './Logo';
import { Marco } from './Marco';
import { numero } from './numeros';
import { Secciones, tramosDe } from './Secciones';
import { type Columna, type LineaSumada, porSeccion, Tabla } from './Tabla';
import type { Calculado, EmpresaBreve, Seccion } from './tipos';

interface Datos {
  catalogo: Seccion[]; empresa: EmpresaBreve; mes: string; estado?: string;
  columnas: Columna[]; indicadores: LineaSumada[]; calculados: Calculado[];
  /** Lo que va entre la tabla y los cálculos. */
  children: ReactNode; pie?: ReactNode;
}

/** El reporte de una orden: números ya sumados, por sección. */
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
      {actual && <><h1>{actual.nombre}</h1><Tabla conTotal filas={actual.filas} columnas={columnas.length > 1 ? columnas : []} /></>}
      {children}
      <h2>Lo que se calcula con estos datos</h2>
      <dl className="calculados">{calculados.map((c) => <div key={c.nombre}><dt>{c.nombre}</dt><dd>{numero(c.valor)}{c.valor !== null && ` ${c.unidad}`}</dd></div>)}</dl>
      {pie}
    </Marco>
  );
}

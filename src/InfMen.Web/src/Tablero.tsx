import { useState } from 'react';
import { Anillo, type Tono } from './Anillo';
import { ArribaDelMes, type DatosDeVista, type Vista } from './ArribaDelMes';
import { ExamenesDeTodas } from './Examenes';
import { nombreDeMes } from './fechas';
import { Fila, iniciales } from './Fila';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { PorEmpresa } from './PorEmpresa';
import { Revision } from './Revision';
import { useSesion } from './sesion';
import type { EmpresaBreve, QueFalta, Reporte, ReporteResumen, Tablero as DatosDelMes } from './tipos';
import { useDatos } from './useDatos';

/** El inicio de supervisión y administración: los números de un mes por empresa, o cómo va orden por orden. */
export function Tablero({ mes, vista }: { mes: string; vista: Vista }) {
  const { api } = useSesion();
  const { datos, error, poner, recargar } = useDatos(() => api.leer<DatosDelMes>(mes ? `reportes?mes=${mes}` : 'reportes'), [api, mes]);
  if (!datos) return <Esperando error={error} recargar={recargar} />;
  const Elegida = vista === 'orden' ? PorOrden : PorEmpresa;
  return <Elegida datos={datos} poner={poner} recargar={recargar} />;
}

/** Una orden o, sin número, una empresa que no tiene ninguna ese mes. Sin reporte, el motivo dice qué falta. */
interface Renglon { id: string; empresa: EmpresaBreve; orden: string | null; tono: Tono; texto: string; reporteId?: number; motivo?: string }

function comoVa({ estado, entregas }: ReporteResumen): { tono: Tono; texto: string } {
  if (estado === 'Cerrado') return { tono: 'hielo', texto: 'Cerrada' };
  if (estado === 'EnRevision') return { tono: 'ambar', texto: 'Por revisar' };
  const esperan = entregas.filter((e) => e.estado === 'Borrador' || e.estado === 'Devuelta').length;
  return { tono: 'espera', texto: esperan === 1 ? 'Espera a un médico' : `Espera a ${esperan} médicos` };
}

const FALTA: Record<QueFalta, string> = { Orden: 'Sin orden', Titular: 'Sin titular', Abrir: 'Falta abrir' };

const renglonesDe = ({ reportes, sinReporte }: DatosDelMes): Renglon[] => [
  ...reportes.map((r): Renglon => ({ id: `reporte-${r.id}`, empresa: r.empresa, orden: r.ordenNumero, ...comoVa(r), reporteId: r.id })),
  ...sinReporte.map(({ id, razonSocial, ordenNumero, falta, motivo }): Renglon => ({ id: `${id}-${ordenNumero}`, empresa: { id, razonSocial }, orden: ordenNumero, tono: 'apagado', texto: FALTA[falta], motivo })),
];

function titular(porRevisar: number) {
  if (!porRevisar) return 'No queda nada por revisar';
  return `${porRevisar === 1 ? '1 orden espera' : `${porRevisar} órdenes esperan`} tu revisión`;
}

/** Cómo va un mes, orden por orden, con lo que se puede decidir en cada una. */
function PorOrden({ datos, poner, recargar }: DatosDeVista) {
  const [elegida, setElegida] = useState<string | null>(null);
  const lista = renglonesDe(datos);
  const con = (tono: Tono) => lista.filter((r) => r.tono === tono).length;
  const alternar = (id: string) => setElegida((actual) => (actual === id ? null : id));
  return (
    <Marco
      arriba={<ArribaDelMes datos={datos} vista="orden" titulo={titular(con('ambar'))} poner={poner} />}
      izquierda={(
        <>
          <Anillo tramos={lista.map((r) => ({ id: r.id, tono: r.tono, letras: iniciales(r.empresa.razonSocial), esta: r.id === elegida, elegir: () => alternar(r.id) }))}>
            <span className="numero">{con('hielo')}<span className="de">/{lista.filter((r) => r.orden !== null).length}</span></span><span>cerradas en {nombreDeMes(datos.mes)}</span>
          </Anillo>
          <ExamenesDeTodas hasta={datos.mes} />
        </>
      )}
    >
      <ul className="lista">
        {lista.map((r) => (
          <li key={r.id} className={r.id === elegida ? 'abierta' : undefined}>
            <Fila tono={r.tono} nombre={r.empresa.razonSocial} texto={r.texto} abierta={r.id === elegida} alElegir={() => alternar(r.id)}>{r.orden !== null && `Orden ${r.orden}`}</Fila>
            {r.id === elegida && (
              <div className="dentro">
                <Logo empresa={r.empresa} />
                {r.reporteId ? <Detalle id={r.reporteId} alCambiar={recargar} /> : <p className="suave">{r.motivo}</p>}
                <a className="suelto" href={`#/empresas/${r.empresa.id}`}>Ver la ficha de la empresa</a>
              </div>
            )}
          </li>
        ))}
      </ul>
    </Marco>
  );
}

function Detalle({ id, alCambiar }: { id: number; alCambiar: () => void }) {
  const { api } = useSesion();
  const { datos, error, poner } = useDatos(() => api.leer<Reporte>(`reportes/${id}`), [api, id]);
  if (!datos) return <p role="status" className="suave">{error || 'Cargando…'}</p>;
  return <Revision reporte={datos} alCambiar={(nuevo) => { poner(nuevo); alCambiar(); }} />;
}

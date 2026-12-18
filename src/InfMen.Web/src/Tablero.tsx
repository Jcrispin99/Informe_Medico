import { useState } from 'react';
import { Anillo, type Tono } from './Anillo';
import { Examenes } from './Examenes';
import { mesLargo, mesPorReportar, moverMes, nombreDeMes } from './fechas';
import { Fila, iniciales } from './Fila';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { abrirReporte } from './ReporteSumado';
import { Revision } from './Revision';
import { useSesion } from './sesion';
import type { EmpresaBreve, ExamenesDelMes, ReporteResumen, Tablero as DatosDelMes } from './tipos';
import { mensajeDe, useDatos } from './useDatos';

/** Una empresa en el tablero, tenga reporte o no. */
interface Renglon { empresa: EmpresaBreve; tono: Tono; texto: string; reporte?: ReporteResumen; motivo?: string }

function conReporte(reporte: ReporteResumen): Renglon {
  const { empresa, estado, entregas } = reporte;
  if (estado === 'Cerrado') return { empresa, reporte, tono: 'hielo', texto: 'Cerrada' };
  if (estado === 'EnRevision') return { empresa, reporte, tono: 'ambar', texto: 'Por revisar' };
  const esperan = entregas.filter((e) => e.estado === 'Borrador' || e.estado === 'Devuelta').length;
  return { empresa, reporte, tono: 'espera', texto: esperan === 1 ? 'Espera a un médico' : `Espera a ${esperan} médicos` };
}

const renglones = ({ reportes, sinReporte }: DatosDelMes): Renglon[] => [
  ...reportes.map(conReporte),
  ...sinReporte.map((s): Renglon => ({ empresa: s, tono: 'apagado', texto: s.tieneOrden ? 'Falta abrir' : 'Sin orden', motivo: s.motivo })),
];

function titular(empresas: number, porRevisar: number, decide: boolean) {
  if (!empresas) return 'Todavía no hay empresas';
  if (!porRevisar) return 'No queda nada por revisar';
  if (!decide) return porRevisar === 1 ? '1 empresa por revisar' : `${porRevisar} empresas por revisar`;
  return porRevisar === 1 ? '1 empresa espera tu revisión' : `${porRevisar} empresas esperan tu revisión`;
}

/** El inicio de supervisión y administración: cómo va cada empresa en un mes. */
export function Tablero({ mes }: { mes: string }) {
  const { api, usuario } = useSesion();
  const { datos, error, poner, recargar } = useDatos(() => api.leer<DatosDelMes>(mes ? `reportes?mes=${mes}` : 'reportes'), [api, mes]);
  const [elegida, setElegida] = useState<number | null>(null);
  const [falloAlAbrir, setFalloAlAbrir] = useState('');
  if (!datos) return <Esperando error={error} recargar={recargar} />;

  const decide = usuario.rol === 'Supervisor';
  const administra = usuario.rol === 'Administrador';
  const lista = renglones(datos);
  const cerradas = datos.reportes.filter((r) => r.estado === 'Cerrado').length;
  const porAbrir = datos.sinReporte.filter((s) => s.tieneOrden).length;
  const alternar = (id: number) => setElegida((actual) => (actual === id ? null : id));
  const abrir = () => api.mandar<DatosDelMes>('POST', 'reportes/abrir', { mes: datos.mes }).then(poner, (e: unknown) => setFalloAlAbrir(mensajeDe(e)));

  return (
    <Marco izquierda={(
      <>
        <CambiarMes mes={datos.mes} />
        <Anillo tramos={lista.map((r) => ({ id: r.empresa.id, tono: r.tono, letras: iniciales(r.empresa.razonSocial), esta: r.empresa.id === elegida, elegir: () => alternar(r.empresa.id) }))}>
          <span className="numero">{cerradas}<span className="de">/{datos.reportes.length + porAbrir}</span></span><span>cerradas en {nombreDeMes(datos.mes)}</span>
        </Anillo>
        <ExamenesHasta mes={datos.mes} />
      </>
    )}
    >
      <h1>{titular(lista.length, datos.reportes.filter((r) => r.estado === 'EnRevision').length, decide)}</h1>
      {lista.length === 0 && <p>Cada empresa con su orden de servicio aparecerá aquí en cuanto se cargue.</p>}
      {lista.length === 0 && administra && <div className="botones"><a className="boton principal" href="#/empresas/nueva">Agregar la primera empresa</a></div>}
      {decide && porAbrir > 0 && <div className="botones"><button type="button" className="boton principal" onClick={() => void abrir()}>Abrir {nombreDeMes(datos.mes)}</button></div>}
      {falloAlAbrir && <p role="alert" className="error">{falloAlAbrir}</p>}
      <ul className="lista">
        {lista.map(({ empresa, tono, texto, reporte, motivo }) => (
          <li key={empresa.id} className={empresa.id === elegida ? 'abierta' : undefined}>
            <Fila tono={tono} nombre={empresa.razonSocial} texto={texto} abierta={empresa.id === elegida} alElegir={() => alternar(empresa.id)} />
            {empresa.id === elegida && (
              <div className="dentro"><Logo empresa={empresa} />{reporte ? <Detalle id={reporte.id} alCambiar={recargar} /> : <p className="suave">{motivo}</p>}{administra && <a className="suelto" href={`#/empresas/${empresa.id}`}>Ver la ficha de la empresa</a>}</div>
            )}
          </li>
        ))}
      </ul>
    </Marco>
  );
}

function CambiarMes({ mes }: { mes: string }) {
  const enlace = (destino: string, flecha: string) => <a href={`#/mes/${destino}`} aria-label={`Ver ${nombreDeMes(destino)}`}>{flecha}</a>;
  return (
    <div className="cambiar-mes">
      {enlace(moverMes(mes, -1), '‹')}<strong>{mesLargo(mes)}</strong>{mes < mesPorReportar() && enlace(moverMes(mes, 1), '›')}
    </div>
  );
}

/** El gráfico acompaña: si no llega, el tablero sigue sirviendo. */
function ExamenesHasta({ mes }: { mes: string }) {
  const { api } = useSesion();
  const { datos } = useDatos(() => api.leer<ExamenesDelMes[]>(`reportes/examenes?hasta=${mes}`), [api, mes]);
  return datos && <Examenes meses={datos} />;
}

function Detalle({ id, alCambiar }: { id: number; alCambiar: () => void }) {
  const { api } = useSesion();
  const { datos, error, poner } = useDatos(() => abrirReporte(api, id), [api, id]);
  if (!datos) return <p role="status" className="suave">{error || 'Cargando…'}</p>;
  return <Revision {...datos} alCambiar={(reporte) => { poner({ ...datos, reporte }); alCambiar(); }} />;
}

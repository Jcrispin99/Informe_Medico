import { useState } from 'react';
import { Anillo, type Tono } from './Anillo';
import { Examenes } from './Examenes';
import { mesActual, mesLargo, moverMes, nombreDeMes } from './fechas';
import { Fila, iniciales } from './Fila';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { OrdenesDelMes, type OrdenPorVer } from './OrdenesDelMes';
import { Revision } from './Revision';
import { useSesion } from './sesion';
import type { EmpresaBreve, ExamenesDelMes, QueFalta, Reporte, ReporteResumen, Tablero as DatosDelMes } from './tipos';
import { mensajeDe, useDatos } from './useDatos';

/** Una orden o, en la otra vista, una empresa con todas las suyas. Sin órdenes, la empresa no tiene ninguna ese mes. */
interface Renglon { id: string; empresa: EmpresaBreve; tono: Tono; texto: string; ordenes: OrdenPorVer[]; motivo?: string }
export type Vista = 'orden' | 'empresa';

function comoVa({ estado, entregas }: ReporteResumen): { tono: Tono; texto: string } {
  if (estado === 'Cerrado') return { tono: 'hielo', texto: 'Cerrada' };
  if (estado === 'EnRevision') return { tono: 'ambar', texto: 'Por revisar' };
  const esperan = entregas.filter((e) => e.estado === 'Borrador' || e.estado === 'Devuelta').length;
  return { tono: 'espera', texto: esperan === 1 ? 'Espera a un médico' : `Espera a ${esperan} médicos` };
}

const FALTA: Record<QueFalta, string> = { Orden: 'Sin orden', Titular: 'Sin titular', Abrir: 'Falta abrir' };

function porOrden({ reportes, sinReporte }: DatosDelMes): Renglon[] {
  return [
    ...reportes.map((r): Renglon => { const va = comoVa(r); return { id: `reporte-${r.id}`, empresa: r.empresa, ...va, ordenes: [{ numero: r.ordenNumero, texto: va.texto, reporteId: r.id }] }; }),
    ...sinReporte.map(({ id, razonSocial, ordenNumero, falta, motivo }): Renglon => ({
      id: `${id}-${ordenNumero}`, empresa: { id, razonSocial }, tono: 'apagado', texto: FALTA[falta], motivo, ordenes: ordenNumero === null ? [] : [{ numero: ordenNumero, texto: FALTA[falta] }],
    })),
  ];
}

/** Cómo va una empresa con varias órdenes: primero, si alguna espera a quien supervisa. */
function resumir(suyas: Renglon[]): { tono: Tono; texto: string } {
  const con = (tono: Tono) => suyas.filter((r) => r.tono === tono).length;
  const porRevisar = con('ambar');
  if (porRevisar) return { tono: 'ambar', texto: porRevisar === 1 ? '1 orden por revisar' : `${porRevisar} órdenes por revisar` };
  if (con('hielo') === suyas.length) return { tono: 'hielo', texto: 'Cerrada' };
  return { tono: 'espera', texto: `${con('hielo')} de ${suyas.length} cerradas` };
}

/** Con una sola orden, la empresa va como va su orden. */
const porEmpresa = (renglones: Renglon[]): Renglon[] =>
  renglones.filter((r, i) => renglones.findIndex((otro) => otro.empresa.id === r.empresa.id) === i).map((primera) => {
    const suyas = renglones.filter((r) => r.empresa.id === primera.empresa.id);
    return { ...primera, id: `empresa-${primera.empresa.id}`, ordenes: suyas.flatMap((r) => r.ordenes), ...(suyas.length > 1 && resumir(suyas)) };
  });

const CUANTAS: Record<Vista, [una: string, varias: string]> = { orden: ['1 orden espera', 'órdenes esperan'], empresa: ['1 empresa espera', 'empresas esperan'] };
function titular(renglones: number, porRevisar: number, vista: Vista) {
  if (!renglones) return 'Todavía no hay empresas';
  if (!porRevisar) return 'No queda nada por revisar';
  const [una, varias] = CUANTAS[vista];
  return `${porRevisar === 1 ? una : `${porRevisar} ${varias}`} tu revisión`;
}

/** Las direcciones del tablero: el mes y cómo verlo. */
const direccion = (mes: string, vista: Vista) => `#/mes/${mes}${vista === 'empresa' ? '/empresas' : ''}`;
const queOrdenes = (ordenes: OrdenPorVer[]) => (ordenes.length > 1 ? `${ordenes.length} órdenes` : ordenes[0] && `Orden ${ordenes[0].numero}`);

/** El inicio de supervisión y administración: cómo va un mes, orden por orden o empresa por empresa. */
export function Tablero({ mes, vista }: { mes: string; vista: Vista }) {
  const { api } = useSesion();
  const { datos, error, poner, recargar } = useDatos(() => api.leer<DatosDelMes>(mes ? `reportes?mes=${mes}` : 'reportes'), [api, mes]);
  const [elegida, setElegida] = useState<string | null>(null);
  const [falloAlAbrir, setFalloAlAbrir] = useState('');
  if (!datos) return <Esperando error={error} recargar={recargar} />;

  const ordenes = porOrden(datos);
  const lista = vista === 'orden' ? ordenes : porEmpresa(ordenes);
  const con = (tono: Tono) => lista.filter((r) => r.tono === tono).length;
  const faltaAbrir = datos.sinReporte.some((s) => s.falta === 'Abrir');
  const alternar = (id: string) => setElegida((actual) => (actual === id ? null : id));
  const abrir = () => api.mandar<DatosDelMes>('POST', 'reportes/abrir', { mes: datos.mes }).then(poner, (e: unknown) => setFalloAlAbrir(mensajeDe(e)));

  return (
    <Marco izquierda={(
      <>
        <CambiarMes mes={datos.mes} vista={vista} />
        <Anillo tramos={lista.map((r) => ({ id: r.id, tono: r.tono, letras: iniciales(r.empresa.razonSocial), esta: r.id === elegida, elegir: () => alternar(r.id) }))}>
          <span className="numero">{con('hielo')}<span className="de">/{lista.filter((r) => r.ordenes.length).length}</span></span><span>cerradas en {nombreDeMes(datos.mes)}</span>
        </Anillo>
        <ExamenesHasta mes={datos.mes} />
      </>
    )}
    >
      <CambiarVista mes={datos.mes} vista={vista} />
      <h1>{titular(lista.length, con('ambar'), vista)}</h1>
      {lista.length === 0 && <p>Cada empresa con su orden de servicio aparecerá aquí en cuanto se cargue.</p>}
      {lista.length === 0 && <div className="botones"><a className="boton principal" href="#/empresas/nueva">Agregar la primera empresa</a></div>}
      {faltaAbrir && <div className="botones"><button type="button" className="boton principal" onClick={() => void abrir()}>Abrir {nombreDeMes(datos.mes)}</button></div>}
      {falloAlAbrir && <p role="alert" className="error">{falloAlAbrir}</p>}
      <ul className="lista">
        {lista.map((r) => (
          <li key={r.id} className={r.id === elegida ? 'abierta' : undefined}>
            <Fila tono={r.tono} nombre={r.empresa.razonSocial} texto={r.texto} abierta={r.id === elegida} alElegir={() => alternar(r.id)}>{queOrdenes(r.ordenes)}</Fila>
            {r.id === elegida && (
              <div className="dentro">
                <Logo empresa={r.empresa} />
                {vista === 'orden' ? <DeOrden {...r} alCambiar={recargar} /> : <DeEmpresa {...r} mes={datos.mes} />}
                <a className="suelto" href={`#/empresas/${r.empresa.id}`}>Ver la ficha de la empresa</a>
              </div>
            )}
          </li>
        ))}
      </ul>
    </Marco>
  );
}

/** Lo que se abre al elegir una orden: sus médicos y lo que se puede decidir. */
function DeOrden({ ordenes: [orden], motivo, alCambiar }: Renglon & { alCambiar: () => void }) {
  return orden?.reporteId ? <Detalle id={orden.reporteId} alCambiar={alCambiar} /> : <p className="suave">{motivo}</p>;
}

/** Lo que se abre al elegir una empresa: sus órdenes, y la suma si alguna ya tiene reporte. */
function DeEmpresa({ empresa, ordenes, motivo, mes }: Renglon & { mes: string }) {
  if (!ordenes.length) return <p className="suave">{motivo}</p>;
  return (
    <>
      <OrdenesDelMes ordenes={ordenes} />
      {ordenes.some((o) => o.reporteId) && <a className="suelto" href={`#/empresa/${empresa.id}/${mes}`}>Ver la suma de la empresa</a>}
    </>
  );
}

function CambiarVista({ mes, vista }: { mes: string; vista: Vista }) {
  const enlace = (a: Vista, texto: string) => <a href={direccion(mes, a)} aria-current={a === vista ? 'page' : undefined}>{texto}</a>;
  return <nav aria-label="Cómo verlo" className="lugares vistas">{enlace('orden', 'Por orden')}{enlace('empresa', 'Por empresa')}</nav>;
}

function CambiarMes({ mes, vista }: { mes: string; vista: Vista }) {
  const enlace = (destino: string, flecha: string) => <a href={direccion(destino, vista)} aria-label={`Ver ${nombreDeMes(destino)}`}>{flecha}</a>;
  return (
    <div className="cambiar-mes">
      {enlace(moverMes(mes, -1), '‹')}<strong>{mesLargo(mes)}</strong>{mes < mesActual() && enlace(moverMes(mes, 1), '›')}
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
  const { datos, error, poner } = useDatos(() => api.leer<Reporte>(`reportes/${id}`), [api, id]);
  if (!datos) return <p role="status" className="suave">{error || 'Cargando…'}</p>;
  return <Revision reporte={datos} alCambiar={(nuevo) => { poner(nuevo); alCambiar(); }} />;
}

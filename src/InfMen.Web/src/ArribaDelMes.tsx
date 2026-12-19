import { useState } from 'react';
import { Encabezado } from './Encabezado';
import { nombreDeMes } from './fechas';
import { useSesion } from './sesion';
import type { Tablero } from './tipos';
import { mensajeDe } from './useDatos';

export type Vista = 'orden' | 'empresa';
/** Lo que recibe cada manera de ver el mes. */
export interface DatosDeVista { datos: Tablero; poner: (datos: Tablero) => void; recargar: () => void }

const VISTAS: Record<Vista, { texto: string; cola: string }> = { orden: { texto: 'Por orden', cola: '' }, empresa: { texto: 'Por empresa', cola: '/empresas' } };
export const direccionDe = (mes: string, vista: Vista) => `#/mes/${mes}${VISTAS[vista].cola}`;

/** Lo que comparten las dos maneras de ver un mes: cómo verlo, qué mes es y, si falta, abrirlo o agregar la primera empresa. */
export function ArribaDelMes({ datos, vista, titulo, poner }: { datos: Tablero; vista: Vista; titulo: string; poner: (datos: Tablero) => void }) {
  const { api } = useSesion();
  const [fallo, setFallo] = useState('');
  const { mes, reportes, sinReporte } = datos;
  const vacio = !reportes.length && !sinReporte.length;
  const abrir = () => api.mandar<Tablero>('POST', 'reportes/abrir', { mes }).then(poner, (e: unknown) => setFallo(mensajeDe(e)));
  return (
    <>
      <nav aria-label="Cómo verlo" className="lugares vistas">
        {(['orden', 'empresa'] as const).map((v) => <a key={v} href={direccionDe(mes, v)} aria-current={v === vista ? 'page' : undefined}>{VISTAS[v].texto}</a>)}
      </nav>
      <Encabezado titulo={vacio ? 'Todavía no hay empresas' : titulo} mes={mes} direccion={(otro) => direccionDe(otro, vista)} />
      {vacio && <p>Cada empresa con su orden de servicio aparecerá aquí en cuanto se cargue.</p>}
      {vacio && <div className="botones"><a className="boton principal" href="#/empresas/nueva">Agregar la primera empresa</a></div>}
      {sinReporte.some((s) => s.falta === 'Abrir') && <div className="botones"><button type="button" className="boton principal" onClick={() => void abrir()}>Abrir {nombreDeMes(mes)}</button></div>}
      {fallo && <p role="alert" className="error">{fallo}</p>}
    </>
  );
}

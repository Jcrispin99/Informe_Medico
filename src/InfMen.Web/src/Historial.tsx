import { useState } from 'react';
import { momento } from './fechas';
import { nombresDe } from './hoja';
import { useSesion } from './sesion';
import type { Accion, Movimiento, Seccion } from './tipos';
import { mensajeDe } from './useDatos';

const deOtro = (m: Movimiento) => m.medico !== null && m.medico !== m.quien;
const QUE_HIZO: Record<Accion, (m: Movimiento, indicador: string) => string> = {
  Abierto: () => 'abrió el mes',
  ValorCambiado: (m, indicador) => `cambió «${indicador}» de ${m.antes ?? 'vacío'} a ${m.despues ?? 'vacío'}${deOtro(m) ? ` en la entrega de ${m.medico}` : ''}`,
  Enviada: (m) => (deOtro(m) ? `envió la entrega de ${m.medico}` : 'envió su entrega'),
  Devuelta: (m) => `devolvió la entrega de ${m.medico}`,
  Retirada: (m) => `retiró a ${m.medico}`,
  TitularCambiado: (m) => `nombró titular a ${m.medico}`,
  Cerrado: () => 'cerró el reporte',
  Reabierto: () => 'reabrió el reporte',
};
const contar = (m: Movimiento, catalogo: Seccion[]) => `${m.quien} ${QUE_HIZO[m.accion](m, nombresDe(catalogo, [m.codigo ?? '']).join())}${m.motivo ? `: «${m.motivo}»` : ''}`;

/** Se pide solo si alguien quiere verlo. */
export function Historial({ catalogo, reporte }: { catalogo: Seccion[]; reporte: number }) {
  const { api } = useSesion();
  const [movimientos, setMovimientos] = useState<Movimiento[] | null>(null);
  const [error, setError] = useState('');
  const pedir = () => api.leer<Movimiento[]>(`reportes/${reporte}/historial`).then(setMovimientos, (e: unknown) => setError(mensajeDe(e)));

  if (!movimientos) return <div className="botones"><button type="button" className="boton" onClick={() => void pedir()}>Ver el historial</button>{error && <p role="alert" className="error">{error}</p>}</div>;
  return (
    <section>
      <h2 id="historial">Historial</h2>
      <ol className="historial" aria-labelledby="historial">{movimientos.toReversed().map((m, i) => <li key={movimientos.length - i}><small>{momento(m.cuando)}</small>{contar(m, catalogo)}</li>)}</ol>
    </section>
  );
}

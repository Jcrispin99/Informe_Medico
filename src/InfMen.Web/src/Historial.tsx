import { useState } from 'react';
import { momento } from './fechas';
import { useSesion } from './sesion';
import type { Accion, Movimiento } from './tipos';
import { mensajeDe } from './useDatos';

const QUE_HIZO: Record<Accion, (m: Movimiento) => string> = {
  Abierto: () => 'abrió el mes',
  ValorCambiado: (m) => `cambió ${m.codigo} de ${m.antes ?? 'vacío'} a ${m.despues ?? 'vacío'}`,
  Enviada: () => 'envió su entrega',
  Devuelta: (m) => `devolvió la entrega de ${m.medico}`,
  Retirada: (m) => `retiró a ${m.medico}`,
  TitularCambiado: (m) => `nombró titular a ${m.medico}`,
  Cerrado: () => 'cerró el reporte',
  Reabierto: () => 'reabrió el reporte',
};
const contar = (m: Movimiento) => `${m.quien} ${QUE_HIZO[m.accion](m)}${m.motivo ? `: «${m.motivo}»` : ''}`;

/** Se pide solo si alguien quiere verlo. */
export function Historial({ reporte }: { reporte: number }) {
  const { api } = useSesion();
  const [movimientos, setMovimientos] = useState<Movimiento[] | null>(null);
  const [error, setError] = useState('');
  const pedir = () => api.leer<Movimiento[]>(`reportes/${reporte}/historial`).then(setMovimientos, (e: unknown) => setError(mensajeDe(e)));

  if (!movimientos) return <div className="botones"><button type="button" className="boton" onClick={() => void pedir()}>Ver el historial</button>{error && <p role="alert" className="error">{error}</p>}</div>;
  return (
    <section>
      <h2 id="historial">Historial</h2>
      <ol className="historial" aria-labelledby="historial">{movimientos.toReversed().map((m, i) => <li key={movimientos.length - i}><small>{momento(m.cuando)}</small>{contar(m)}</li>)}</ol>
    </section>
  );
}

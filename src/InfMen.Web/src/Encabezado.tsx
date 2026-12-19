import type { ReactNode } from 'react';
import { mesActual, mesLargo, moverMes, nombreDeMes } from './fechas';

interface Datos { titulo: string; mes: string; /** A dónde lleva cada mes. */ direccion: (mes: string) => string; children?: ReactNode }

/** De qué es lo que se mira y de qué mes. El mes se mueve hasta el actual, no más allá. */
export function Encabezado({ titulo, mes, direccion, children }: Datos) {
  const enlace = (destino: string, flecha: string) => <a href={direccion(destino)} aria-label={`Ver ${nombreDeMes(destino)}`}>{flecha}</a>;
  return (
    <div className="encabezado">
      {children}
      <h1>{titulo}</h1>
      <div className="cambiar-mes">
        {enlace(moverMes(mes, -1), '‹')}<strong>{mesLargo(mes)}</strong>{mes < mesActual() && enlace(moverMes(mes, 1), '›')}
      </div>
    </div>
  );
}

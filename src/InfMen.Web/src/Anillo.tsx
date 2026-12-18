import type { ReactNode } from 'react';
import { centro, tramo } from './trazos';

export type Tono = 'ambar' | 'hielo' | 'espera' | 'apagado';
export interface Tramo {
  id: number; tono: Tono; esta?: boolean; elegir?: () => void;
  /** Cuánto está lleno, de 0 a 1. */
  parte?: number;
  /** Un trazo en una caja de 24, o unas letras. */
  icono?: string; letras?: string;
}

const LADO_ICONO = 28;
/** Con más tramos que estos, los dibujos ya no caben. */
const MAXIMO_CON_DIBUJO = 16;
/** Desde aquí, el dibujo queda sobre la parte llena. */
const PARTE_BAJO_EL_DIBUJO = 0.6;

/** El anillo de luz. Es un resumen para la vista: todo lo que se toca aquí está también en la lista de al lado. */
export function Anillo({ tramos, children }: { tramos: Tramo[]; children: ReactNode }) {
  const n = tramos.length;
  return (
    <div className="anillo">
      <svg aria-hidden="true" viewBox="0 0 480 480">
        {n === 0 && <circle className="tramo apagado" cx="240" cy="240" r="196" />}
        {tramos.map(({ id, tono, esta, elegir, parte = 1, icono, letras }, i) => {
          const sobreLuz = parte > PARTE_BAJO_EL_DIBUJO && (tono === 'ambar' || tono === 'hielo');
          const medio = centro(i, n, 0);
          const esquina = centro(i, n, LADO_ICONO);
          return (
            <g key={id} className={`${esta ? 'esta ' : ''}${elegir ? 'elegible ' : ''}${sobreLuz ? 'sobre-luz' : ''}`} onClick={elegir}>
              <path className={`tramo ${parte < 1 ? 'espera' : tono}`} d={tramo(i, n)} />
              {parte < 1 && <path className={`tramo ${tono}`} d={tramo(i, n, parte)} />}
              {n <= MAXIMO_CON_DIBUJO && icono && <svg className="icono" x={esquina.x} y={esquina.y} width={LADO_ICONO} height={LADO_ICONO} viewBox="0 0 24 24"><path d={icono} /></svg>}
              {n <= MAXIMO_CON_DIBUJO && letras && <text className="letras" x={medio.x} y={medio.y}>{letras}</text>}
            </g>
          );
        })}
      </svg>
      <div className="anillo-centro">{children}</div>
    </div>
  );
}

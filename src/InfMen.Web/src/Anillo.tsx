import { type ReactNode, useId } from 'react';
import { centro, tramo } from './trazos';

export type Tono = 'ambar' | 'hielo' | 'espera' | 'apagado';
export interface Tramo {
  id: number | string; tono: Tono; esta?: boolean; elegir?: () => void;
  /** Cuánto está lleno, de 0 a 1. */
  parte?: number;
  /** Un trazo en una caja de 24, o unas letras. */
  icono?: string; letras?: string;
}

const CAJA = 480;
const LADO_ICONO = 28;
/** Con más tramos que estos, los dibujos ya no caben. */
const MAXIMO_CON_DIBUJO = 16;

/** El anillo de luz. Es un resumen para la vista: todo lo que se toca aquí está también en la lista de al lado. */
export function Anillo({ tramos, children }: { tramos: Tramo[]; children: ReactNode }) {
  return (
    <div className="anillo">
      <svg aria-hidden="true" viewBox={`0 0 ${CAJA} ${CAJA}`}>
        {tramos.length === 0 && <circle className="tramo apagado" cx="240" cy="240" r="196" />}
        {tramos.map((t, i) => <Luz key={t.id} {...t} i={i} n={tramos.length} />)}
      </svg>
      <div className="anillo-centro">{children}</div>
    </div>
  );
}

function Luz({ tono, esta, elegir, parte = 1, icono, letras, i, n }: Tramo & { i: number; n: number }) {
  const mascara = useId();
  const aMedias = parte < 1;
  const encendido = tono === 'ambar' || tono === 'hielo';
  const lleno = tramo(i, n, parte);
  const dibujo = (tinta: 'clara' | 'oscura') => n <= MAXIMO_CON_DIBUJO && <Dibujo tinta={tinta} icono={icono} letras={letras} i={i} n={n} />;
  return (
    <g className={[esta && 'esta', elegir && 'elegible'].filter(Boolean).join(' ')} onClick={elegir}>
      <path className={`tramo ${aMedias ? 'espera' : tono}`} d={tramo(i, n)} />
      {aMedias && <path className={`tramo ${tono}`} d={lleno} />}
      {dibujo(encendido && !aMedias ? 'oscura' : 'clara')}
      {/* A medio llenar, el dibujo va en tinta oscura justo donde hay luz. */}
      {encendido && aMedias && (
        <>
          <mask id={mascara} maskUnits="userSpaceOnUse" x="0" y="0" width={CAJA} height={CAJA}><path d={lleno} fill="none" stroke="white" strokeWidth="80" /></mask>
          <g mask={`url(#${mascara})`}>{dibujo('oscura')}</g>
        </>
      )}
    </g>
  );
}

function Dibujo({ tinta, icono, letras, i, n }: { tinta: string; icono: string | undefined; letras: string | undefined; i: number; n: number }) {
  if (icono) return <svg className={`icono ${tinta}`} {...centro(i, n, LADO_ICONO)} width={LADO_ICONO} height={LADO_ICONO} viewBox="0 0 24 24"><path d={icono} /></svg>;
  return <text className={`letras ${tinta}`} {...centro(i, n, 0)}>{letras}</text>;
}

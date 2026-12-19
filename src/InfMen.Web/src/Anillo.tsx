import { type ReactNode, useId } from 'react';
import { type Arco, centro, repartir, tramo } from './trazos';

export type Tono = 'ambar' | 'hielo' | 'espera' | 'apagado';
export interface Tramo {
  id: number | string; tono: Tono; esta?: boolean; elegir?: () => void;
  /** Cuánto está lleno, de 0 a 1. */
  parte?: number;
  /** Cuánto ocupa frente a los demás. Sin peso, todos ocupan igual. */
  peso?: number;
  /** Avisa cuando se pasa por encima y cuando se sale. */
  mirar?: (encima: boolean) => void;
  /** Un trazo en una caja de 24, o unas letras. */
  icono?: string; letras?: string;
}

const CAJA = 480;
const LADO_ICONO = 28;
/** En un tramo con menos grados que estos, el dibujo ya no cabe. */
const MINIMO_CON_DIBUJO = 14;

/** El anillo de luz. Es un resumen para la vista: todo lo que se toca aquí está también en la lista de al lado. */
export function Anillo({ tramos, children }: { tramos: Tramo[]; children: ReactNode }) {
  const arcos = repartir(tramos.map((t) => t.peso ?? 1));
  const luces = tramos.flatMap((t, i) => { const arco = arcos[i]; return arco?.ancho ? [{ ...t, arco }] : []; });
  return (
    <div className="anillo">
      <svg aria-hidden="true" viewBox={`0 0 ${CAJA} ${CAJA}`}>
        {luces.length === 0 && <circle className="tramo apagado" cx="240" cy="240" r="196" />}
        {luces.map((t) => <Luz key={t.id} {...t} />)}
      </svg>
      <div className="anillo-centro">{children}</div>
    </div>
  );
}

function Luz({ tono, esta, elegir, mirar, parte = 1, icono, letras, arco }: Tramo & { arco: Arco }) {
  const aMedias = parte < 1;
  return (
    <g className={[esta && 'esta', elegir && 'elegible'].filter(Boolean).join(' ')} onClick={elegir} onMouseEnter={mirar && (() => mirar(true))} onMouseLeave={mirar && (() => mirar(false))}>
      <path className={`tramo ${aMedias ? 'espera' : tono}`} d={tramo(arco)} />
      {aMedias && <path className={`tramo ${tono}`} d={tramo(arco, parte)} />}
      {arco.ancho >= MINIMO_CON_DIBUJO && <Dibujo tono={tono} parte={parte} icono={icono} letras={letras} arco={arco} />}
    </g>
  );
}

/** Va en tinta oscura donde hay luz. A medio llenar se pinta dos veces, y la oscura se recorta por lo lleno. */
function Dibujo({ tono, parte, icono, letras, arco }: { tono: Tono; parte: number; icono: string | undefined; letras: string | undefined; arco: Arco }) {
  const mascara = useId();
  const en = (tinta: 'clara' | 'oscura') => (icono
    ? <svg className={`icono ${tinta}`} {...centro(arco, LADO_ICONO)} width={LADO_ICONO} height={LADO_ICONO} viewBox="0 0 24 24"><path d={icono} /></svg>
    : <text className={`letras ${tinta}`} {...centro(arco, 0)}>{letras}</text>);
  if (tono !== 'ambar' && tono !== 'hielo') return en('clara');
  if (parte === 1) return en('oscura');
  return (
    <>
      {en('clara')}
      <mask id={mascara} maskUnits="userSpaceOnUse" x="0" y="0" width={CAJA} height={CAJA}><path d={tramo(arco, parte)} fill="none" stroke="white" strokeWidth="80" /></mask>
      <g mask={`url(#${mascara})`}>{en('oscura')}</g>
    </>
  );
}

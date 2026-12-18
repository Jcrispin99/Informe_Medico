import type { ReactNode } from 'react';
import type { Tono } from './Anillo';

const FORMAS = new Set(['sa', 'sac', 'saa', 'srl', 'eirl', 'de', 'del', 'la', 'el', 'los', 'las', 'y']);

/** Dos letras para reconocer la empresa, sin «S.A.C.» ni artículos. */
export function iniciales(nombre: string) {
  const palabras = nombre.split(/\s+/).filter((p) => p && !FORMAS.has(p.replace(/\./g, '').toLowerCase()));
  return (palabras.length > 1 ? `${palabras[0]?.[0] ?? ''}${palabras[1]?.[0] ?? ''}` : (palabras[0] ?? nombre).slice(0, 2)).toUpperCase();
}

interface Datos { tono: Tono; nombre: string; texto: string; abierta?: boolean; alElegir: () => void; children?: ReactNode }

/** Una empresa en la lista, con la misma luz que su tramo del anillo. */
export function Fila({ tono, nombre, texto, abierta, alElegir, children }: Datos) {
  return (
    <button type="button" className="fila" aria-expanded={abierta} onClick={alElegir}>
      <span aria-hidden="true" className={`punto ${tono}`} />
      <span className="fila-nombre"><strong>{nombre}</strong>{children && <small>{children}</small>}</span>
      <span className={`fila-estado ${tono}`}>{texto}</span>
    </button>
  );
}

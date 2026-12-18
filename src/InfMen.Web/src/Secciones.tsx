import type { Tramo } from './Anillo';
import { ICONOS } from './dibujos';

export interface Avance { numero: number; nombre: string; total: number; faltan: number; conAviso: boolean }

const nota = ({ faltan, conAviso }: Avance) => {
  if (conAviso) return 'No cuadra';
  if (faltan) return faltan === 1 ? 'Falta 1' : `Faltan ${faltan}`;
  return 'Listo';
};

export const tramosDe = (secciones: Avance[], actual: number, elegir: (i: number) => void): Tramo[] =>
  secciones.map((s, i) => ({
    id: s.numero, tono: s.conAviso ? 'ambar' : 'hielo', parte: (s.total - s.faltan) / s.total, icono: ICONOS[s.numero] ?? '', esta: i === actual, elegir: () => elegir(i),
  }));

/** Las secciones del catálogo, con lo que le falta a cada una. */
export function Secciones({ secciones, actual, elegir }: { secciones: Avance[]; actual: number; elegir: (i: number) => void }) {
  return (
    <nav aria-label="Secciones" className="secciones">
      {secciones.map((s, i) => (
        <button type="button" key={s.numero} aria-current={i === actual} onClick={() => elegir(i)}>
          <span>{s.nombre}</span><small className={s.conAviso || s.faltan ? 'atento' : undefined}>{nota(s)}</small>
        </button>
      ))}
    </nav>
  );
}

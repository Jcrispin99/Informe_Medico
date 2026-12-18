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

interface PorElegir { actual: number; elegir: (i: number) => void }

/** La lista que acompaña al anillo: un botón por tramo y, al lado, cómo va. */
export function Indice({ nombre, puntos, actual, elegir }: PorElegir & { nombre: string; puntos: { nombre: string; nota: string; atento: boolean }[] }) {
  return (
    <nav aria-label={nombre} className="secciones">
      {puntos.map((p, i) => (
        <button type="button" key={p.nombre} aria-current={i === actual} onClick={() => elegir(i)}>
          <span>{p.nombre}</span><small className={p.atento ? 'atento' : undefined}>{p.nota}</small>
        </button>
      ))}
    </nav>
  );
}

/** Las secciones del catálogo, con lo que le falta a cada una. */
export function Secciones({ secciones, ...elegible }: PorElegir & { secciones: Avance[] }) {
  return <Indice nombre="Secciones" puntos={secciones.map((s) => ({ nombre: s.nombre, nota: nota(s), atento: s.conAviso || s.faltan > 0 }))} {...elegible} />;
}

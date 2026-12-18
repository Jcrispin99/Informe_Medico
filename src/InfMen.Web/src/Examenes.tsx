import { useState } from 'react';
import { nombreDeMes } from './fechas';
import type { ExamenesDelMes } from './tipos';

/** Exámenes hechos en los últimos seis meses, en todas las empresas. Un mes sin datos no es un cero. */
export function Examenes({ meses }: { meses: ExamenesDelMes[] }) {
  const [elegido, setElegido] = useState<string | null>(null);
  const mayor = Math.max(...meses.map((m) => m.total ?? 0));
  const actual = meses.find((m) => m.mes === elegido) ?? meses.at(-1);
  if (!actual || !meses.some((m) => m.total !== null)) return null;

  const lectura = ({ mes, total }: ExamenesDelMes, que: string) => (total === null ? `Sin datos en ${nombreDeMes(mes)}` : `${total.toLocaleString('es-PE')}${que} en ${nombreDeMes(mes)}`);
  return (
    <section className="examenes">
      <div className="examenes-titulo"><h2>Exámenes médicos por mes</h2><span role="status" className="suave">{lectura(actual, '')}</span></div>
      <p className="suave">De ingreso, anuales y de retiro, en todas las empresas.</p>
      <div className="barras">
        {meses.map((m) => (
          <button type="button" key={m.mes} aria-label={lectura(m, ' exámenes')} className={m === actual ? 'esta' : undefined} onClick={() => setElegido(m.mes)} onMouseEnter={() => setElegido(m.mes)} onFocus={() => setElegido(m.mes)}>
            <span className="barra-hueco"><span className="barra" style={{ height: `${(100 * (m.total ?? 0)) / (mayor || 1)}%` }} /></span>
            <span aria-hidden="true">{nombreDeMes(m.mes).slice(0, 3)}</span>
          </button>
        ))}
      </div>
    </section>
  );
}

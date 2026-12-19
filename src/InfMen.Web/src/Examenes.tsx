import { useState } from 'react';
import { nombreDeMes } from './fechas';
import { numero } from './numeros';
import { useSesion } from './sesion';
import type { ExamenesDelMes } from './tipos';
import { useDatos } from './useDatos';

/** Exámenes hechos en los últimos seis meses. Lo de las órdenes que no se eligieron queda sin luz. Un mes sin datos no es un cero. */
export function Examenes({ meses, de }: { meses: ExamenesDelMes[]; de: string }) {
  const [elegido, setElegido] = useState<string | null>(null);
  const mayor = Math.max(...meses.map((m) => m.total ?? 0)) || 1;
  const actual = meses.find((m) => m.mes === elegido) ?? meses.at(-1);
  if (!actual || !meses.some((m) => m.total !== null)) return null;

  const aMedias = meses.some((m) => m.elegidos !== m.total);
  const lectura = ({ mes, total, elegidos }: ExamenesDelMes, que: string) =>
    (total === null ? `Sin datos en ${nombreDeMes(mes)}` : `${aMedias ? `${numero(elegidos ?? 0)} de ` : ''}${numero(total)}${que} en ${nombreDeMes(mes)}`);
  const alto = (cuantos: number) => ({ height: `${(100 * cuantos) / mayor}%` });
  return (
    <section className="examenes">
      <div className="examenes-titulo"><h2>Exámenes médicos por mes</h2><span role="status" className="suave">{lectura(actual, '')}</span></div>
      <p className="suave">{de}</p>
      <div className="barras">
        {meses.map((m) => (
          <button type="button" key={m.mes} aria-label={lectura(m, ' exámenes')} className={m === actual ? 'esta' : undefined} onClick={() => setElegido(m.mes)} onMouseEnter={() => setElegido(m.mes)} onFocus={() => setElegido(m.mes)}>
            <span className="barra-hueco">
              {m.elegidos !== m.total && <span className="barra sin-luz" style={alto((m.total ?? 0) - (m.elegidos ?? 0))} />}
              <span className="barra" style={alto(m.elegidos ?? 0)} />
            </span>
            <span aria-hidden="true">{nombreDeMes(m.mes).slice(0, 3)}</span>
          </button>
        ))}
      </div>
      {aMedias && <p className="suave">Lo que está sin luz es de las órdenes que no elegiste.</p>}
    </section>
  );
}

/** El gráfico de todas las empresas acompaña: si no llega, el mes sigue sirviendo. */
export function ExamenesDeTodas({ hasta }: { hasta: string }) {
  const { api } = useSesion();
  const { datos } = useDatos(() => api.leer<ExamenesDelMes[]>(`reportes/examenes?hasta=${hasta}`), [api, hasta]);
  return datos && <Examenes meses={datos} de="De ingreso, anuales y de retiro, en todas las empresas." />;
}

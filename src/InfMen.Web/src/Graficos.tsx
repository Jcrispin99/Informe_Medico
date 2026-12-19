import { moverMes, nombreDeMes } from './fechas';
import { numero, sumar } from './numeros';
import type { Calculado, Cifras, Resultado } from './tipos';

/** Una barra de 0 a 1. Es para la vista: el número va siempre escrito al lado. */
export const Medida = ({ parte }: { parte: number }) => <span aria-hidden="true" className="medida"><span className="medida-luz" style={{ width: `${100 * parte}%` }} /></span>;

const retiros = ({ retirosHechos, retirosProgramados }: Cifras) =>
  (retirosHechos === null && retirosProgramados === null ? null : `${numero(retirosHechos)} de ${numero(retirosProgramados)}`);
const escrita = (valor: number | null) => (valor === null ? null : numero(valor));
const CIFRAS: [nombre: string, valor: (cifras: Cifras) => string | null][] = [
  ['Trabajadores', (c) => escrita(c.trabajadores)],
  ['Días de descanso médico', (c) => escrita(c.diasDeDescanso)],
  ['Exámenes de retiro hechos', retiros],
];

/** Lo que va al centro del anillo: cuántos exámenes son y, si se mira solo una parte, de quién. */
export function CuantosExamenes({ cuantos, de }: { cuantos: number | null; de?: string | undefined }) {
  const texto = numero(cuantos);
  return <><span className={texto.length > 4 ? 'numero largo' : 'numero'}>{texto}</span><span className="de-que">{de ?? (cuantos === 1 ? 'examen médico' : 'exámenes médicos')}</span></>;
}

/** Las cifras del mes junto a las del anterior. */
export function CifrasDelMes({ mes, cifras, anterior }: { mes: string; cifras: Cifras; anterior: Cifras }) {
  const previo = nombreDeMes(moverMes(mes, -1));
  return (
    <dl className="cifras">
      {CIFRAS.map(([nombre, valor]) => (
        <div key={nombre}><dt>{nombre}</dt><dd><strong>{valor(cifras) ?? numero(null)}</strong><small>{valor(anterior) === null ? `Sin datos en ${previo}` : `En ${previo}, ${valor(anterior)}`}</small></dd></div>
      ))}
    </dl>
  );
}

/** Cada tipo de examen, repartido por cómo salió. El color nunca va solo: cada parte dice qué es. */
export function Resultados({ resultados }: { resultados: Resultado[] }) {
  return (
    <section className="grafico">
      <h2>Cómo salieron los exámenes</h2>
      {resultados.map(({ nombre, aptos, conRestriccion, noAptos }) => {
        const total = sumar([aptos, conRestriccion, noAptos]);
        const partes = [{ clase: 'aptos', cuantos: aptos, que: aptos === 1 ? 'apto' : 'aptos' }, { clase: 'con-restriccion', cuantos: conRestriccion, que: 'con restricción' }, { clase: 'no-aptos', cuantos: noAptos, que: noAptos === 1 ? 'no apto' : 'no aptos' }];
        return (
          <div key={nombre} className="resultado">
            <div className="resultado-titulo"><strong>{nombre}</strong><span>{total === null ? 'Sin datos' : numero(total)}</span></div>
            {total !== null && (
              <>
                <div aria-hidden="true" className="reparto">{partes.filter((p) => p.cuantos).map((p) => <span key={p.clase} className={p.clase} style={{ flexGrow: p.cuantos ?? 0 }} />)}</div>
                <ul>{partes.map((p) => <li key={p.clase}><span aria-hidden="true" className={`muestra ${p.clase}`} />{numero(p.cuantos)} {p.que}</li>)}</ul>
              </>
            )}
          </div>
        );
      })}
    </section>
  );
}

/** Qué parte de los trabajadores tiene cada enfermedad, de la más a la menos frecuente. */
export function Cronicas({ cronicas }: { cronicas: Calculado[] }) {
  const enOrden = cronicas.toSorted((a, b) => (b.valor ?? -1) - (a.valor ?? -1));
  const mayor = enOrden[0]?.valor || 1;
  return (
    <section className="grafico">
      <h2>Enfermedades crónicas</h2>
      <p className="suave">De cada 100 trabajadores, cuántos la tienen.</p>
      <dl className="cronicas">
        {enOrden.map(({ nombre, valor }) => (
          <div key={nombre}><dt>{nombre}</dt><dd><Medida parte={(valor ?? 0) / mayor} /><span className="cuanto">{valor?.toLocaleString('es-PE', { minimumFractionDigits: 1 }) ?? numero(null)}</span></dd></div>
        ))}
      </dl>
    </section>
  );
}

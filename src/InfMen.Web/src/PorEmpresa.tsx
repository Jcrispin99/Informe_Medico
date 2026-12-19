import { useState } from 'react';
import { Anillo } from './Anillo';
import { ArribaDelMes, type DatosDeVista } from './ArribaDelMes';
import { ExamenesDeTodas } from './Examenes';
import { iniciales } from './Fila';
import { CifrasDelMes, CuantosExamenes, Medida } from './Graficos';
import { Marco } from './Marco';
import { numero, sumar } from './numeros';
import { ir } from './ruta';
import type { EmpresaBreve, ReporteResumen, Tablero } from './tipos';

interface EmpresaDelMes { empresa: EmpresaBreve; examenes: number | null; ordenes: number; porRevisar: number; nota: string }

/** Cuántas órdenes tiene y qué espera de quien supervisa. */
function notaDe(ordenes: number, reportes: ReporteResumen[], porRevisar: number) {
  const sinReporte = ordenes - reportes.length;
  const cerradas = reportes.filter((r) => r.estado === 'Cerrado').length;
  return [
    ordenes === 1 ? '1 orden' : `${ordenes} órdenes`,
    porRevisar > 0 && `${porRevisar} por revisar`,
    sinReporte > 0 && `${sinReporte} sin reporte`,
    cerradas === ordenes && (ordenes === 1 ? 'cerrada' : 'cerradas'),
  ].filter(Boolean).join(', ');
}

/** Cada empresa con todas sus órdenes, de la que hizo más exámenes a la que hizo menos. */
function juntar({ reportes, sinReporte }: Tablero): EmpresaDelMes[] {
  const empresas = new Map([...reportes.map((r) => r.empresa), ...sinReporte.map(({ id, razonSocial }) => ({ id, razonSocial }))].map((e) => [e.id, e]));
  return [...empresas.values()].map((empresa) => {
    const suyos = reportes.filter((r) => r.empresa.id === empresa.id);
    const ordenes = suyos.length + sinReporte.filter((s) => s.id === empresa.id && s.ordenNumero !== null).length;
    const porRevisar = suyos.filter((r) => r.estado === 'EnRevision').length;
    return { empresa, examenes: sumar(suyos.map((r) => r.examenes)), ordenes, porRevisar, nota: ordenes ? notaDe(ordenes, suyos, porRevisar) : 'Sin orden este mes' };
  }).sort((a, b) => (b.examenes ?? -1) - (a.examenes ?? -1));
}

/** Al entrar: los números del mes en todas las empresas. Al elegir una se pasa a su reporte. */
export function PorEmpresa({ datos, poner }: DatosDeVista) {
  const [mirada, setMirada] = useState<number | null>(null);
  const { mes, cifras, anterior } = datos;
  const empresas = juntar(datos);
  const vista = empresas.find((e) => e.empresa.id === mirada);
  return (
    <Marco
      arriba={<ArribaDelMes datos={datos} vista="empresa" titulo="Todas las empresas" poner={poner} />}
      izquierda={(
        <>
          <Anillo tramos={empresas.map(({ empresa, examenes }) => ({
            id: empresa.id, tono: 'hielo', peso: examenes ?? 0, letras: iniciales(empresa.razonSocial), esta: empresa.id === mirada,
            elegir: () => ir('empresa', empresa.id, mes), mirar: (encima) => setMirada(encima ? empresa.id : null),
          }))}
          >
            <CuantosExamenes cuantos={vista ? vista.examenes : cifras.examenes} de={vista?.empresa.razonSocial} />
          </Anillo>
          <ExamenesDeTodas hasta={mes} />
        </>
      )}
    >
      {empresas.length > 0 && <CifrasDelMes mes={mes} cifras={cifras} anterior={anterior} />}
      {empresas.length > 0 && <Lista empresas={empresas} mes={mes} mirar={setMirada} />}
    </Marco>
  );
}

function Lista({ empresas, mes, mirar }: { empresas: EmpresaDelMes[]; mes: string; mirar: (id: number | null) => void }) {
  const mayor = empresas[0]?.examenes || 1;
  const soltar = () => mirar(null);
  return (
    <section className="grafico">
      <div className="examenes-titulo"><h2>Elige una empresa para ver su reporte</h2><span aria-hidden="true" className="suave">Exámenes</span></div>
      <ul className="lista">
        {empresas.map(({ empresa, examenes, ordenes, porRevisar, nota }) => (
          <li key={empresa.id}>
            <a className="fila por-empresa" href={`#/empresa/${empresa.id}/${mes}`} onMouseEnter={() => mirar(empresa.id)} onFocus={() => mirar(empresa.id)} onMouseLeave={soltar} onBlur={soltar}>
              <span className="fila-nombre"><strong>{empresa.razonSocial}</strong><small className={porRevisar ? 'atento' : undefined}>{nota}</small></span>
              {ordenes > 0 && <span className="fila-medida"><Medida parte={(examenes ?? 0) / mayor} /><span className="cuanto">{numero(examenes)}<span className="oculto"> exámenes</span></span></span>}
            </a>
          </li>
        ))}
      </ul>
    </section>
  );
}

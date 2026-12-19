import { useState } from 'react';
import { Anillo } from './Anillo';
import type { Api } from './api';
import { direccionDe } from './ArribaDelMes';
import { Encabezado } from './Encabezado';
import { Examenes } from './Examenes';
import { mesLargo } from './fechas';
import { CifrasDelMes, Cronicas, CuantosExamenes, Resultados } from './Graficos';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { leerCatalogo } from './recursos';
import { ajustar } from './ruta';
import { useSesion } from './sesion';
import { porSeccion, Tabla } from './Tabla';
import type { EstadoReporte, OrdenDelMes, ReporteDeEmpresa as Suma, Seccion } from './tipos';
import { useDatos } from './useDatos';

export const ESTADO: Record<EstadoReporte, string> = { Abierto: 'Faltan entregas', EnRevision: 'Por revisar', Cerrado: 'Cerrada' };
/** La sección con la que se empieza: los exámenes, que es de lo que habla el resto de la pantalla. */
const EXAMENES = 1;

const juntos = new Intl.ListFormat('es');
const nombres = (ordenes: OrdenDelMes[]) => juntos.format(ordenes.map((o) => o.numero));

async function abrir(api: Api, id: string, mes: string, elegidas: number[]) {
  const [catalogo, suma] = await Promise.all([leerCatalogo(api), api.leer<Suma>(`reportes/empresa/${id}?mes=${mes}${elegidas.map((o) => `&ordenes=${o}`).join('')}`)]);
  return { catalogo, suma };
}

/**
 * El reporte de una empresa en un mes: la suma de todas sus órdenes o solo de las que se elijan. Solo se mira: cada orden se revisa y se cierra en su reporte.
 * Lo elegido está en la dirección, así vale al volver y entre un mes y otro.
 */
export function ReporteDeEmpresa({ id, mes, elegidas }: { id: string; mes: string; elegidas: string }) {
  const { api } = useSesion();
  const pedidas = elegidas.split(',').map(Number).filter(Boolean);
  const { datos, error, recargar } = useDatos(() => abrir(api, id, mes, pedidas), [api, id, mes, elegidas]);
  if (!datos || error) return <Esperando error={error} recargar={recargar} />;

  const { catalogo, suma } = datos;
  const { empresa, ordenes, cifras } = suma;
  const { puestas, alternar, todas } = elegir(ordenes, pedidas, (nuevas) => ajustar('empresa', id, mes, ...nuevas));
  const filtrado = ordenes.some((o) => !o.elegida);
  return (
    <Marco
      arriba={(
        <>
          <a className="suelto" href={direccionDe(suma.mes, 'empresa')}>Volver a todas las empresas</a>
          <Encabezado titulo={empresa.razonSocial} mes={suma.mes} direccion={(otro) => `#/${['empresa', id, otro, elegidas].filter(Boolean).join('/')}`}><Logo empresa={empresa} /></Encabezado>
          <div className="filtro">
            {ordenes.length > 1 && (
              <div role="group" aria-label="Órdenes que suma el reporte" className="pastillas">
                <Pastilla nombre="Todas" nota={`${ordenes.length} órdenes`} puesta={!puestas.length} elegir={todas} />
                {ordenes.map((o) => <Pastilla key={o.id} nombre={o.numero} nota={ESTADO[o.estado]} atenta={o.estado === 'EnRevision'} puesta={puestas.includes(o.id)} elegir={() => alternar(o.id)} />)}
              </div>
            )}
            <QueSuma {...suma} />
          </div>
        </>
      )}
      izquierda={(
        <>
          <Anillo tramos={ordenes.map((o) => ({ id: o.id, tono: o.elegida ? 'hielo' : 'espera', peso: o.examenes ?? 0, letras: cola(o.numero), esta: filtrado && o.elegida, elegir: () => alternar(o.id) }))}>
            <CuantosExamenes cuantos={cifras.examenes} />
          </Anillo>
          <Examenes meses={suma.meses} de="De ingreso, anuales y de retiro." />
        </>
      )}
    >
      {ordenes.length > 0 && <Numeros suma={suma} catalogo={catalogo} />}
      <a className="suelto" href={`#/empresas/${id}`}>Ver la ficha de la empresa</a>
    </Marco>
  );
}

/** Lo último del número de una orden, que es lo que cabe en el anillo: «OS-2026-014» es «014». */
const cola = (numero: string) => (numero.split('-').at(-1) ?? '').slice(-4);

/** Ninguna elegida es lo mismo que todas. Se guía por lo pedido y no por lo que ya llegó, para que dos toques seguidos valgan los dos. */
function elegir(ordenes: OrdenDelMes[], pedidas: number[], poner: (elegidas: string[]) => void) {
  const delMes = ordenes.map((o) => o.id);
  const simple = (varias: number[]) => (varias.length === delMes.length ? [] : varias);
  const puestas = simple(delMes.filter((id) => pedidas.includes(id)));
  const cambiar = (nuevas: number[]) => poner(nuevas.length ? [nuevas.join(',')] : []);
  return {
    puestas,
    alternar: (id: number) => cambiar(simple(puestas.includes(id) ? puestas.filter((p) => p !== id) : delMes.filter((o) => o === id || puestas.includes(o)))),
    todas: () => cambiar([]),
  };
}

function Pastilla({ nombre, nota, atenta, puesta, elegir: alElegir }: { nombre: string; nota: string; atenta?: boolean; puesta: boolean; elegir: () => void }) {
  return (
    <button type="button" className="pastilla" aria-pressed={puesta} onClick={alElegir}>
      {puesta && <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24"><path d="M4 12.5l5.5 5.5L20 7" /></svg>}
      <span><strong>{nombre}</strong><small className={atenta ? 'atento' : undefined}>{nota}</small></span>
    </button>
  );
}

/** En palabras: qué órdenes se están sumando y qué puede cambiar esos números. */
function QueSuma({ mes, ordenes, sinReporte, indicadores }: Suma) {
  const suman = ordenes.filter((o) => o.elegida);
  const [unica] = suman.length === 1 ? suman : [];
  return (
    <div role="status" className="que-suma">
      <span className="suave">{frase(mes, ordenes, suman)}</span>
      {avisos(suman, indicadores).map((a) => <span key={a} className="atento">{a}</span>)}
      {sinReporte.map((s) => <span key={s.ordenNumero} className="atento">{s.ordenNumero !== null && `${s.ordenNumero}: `}{s.motivo}</span>)}
      {unica && <a className="suelto" href={`#/reporte/${unica.reporteId}`}>Ver el reporte de la orden {unica.numero}</a>}
    </div>
  );
}

function frase(mes: string, ordenes: OrdenDelMes[], suman: OrdenDelMes[]) {
  if (!ordenes.length) return `No hay reportes en ${mesLargo(mes)}.`;
  if (ordenes.length === 1) return `Su única orden este mes es ${nombres(ordenes)}.`;
  const fuera = ordenes.filter((o) => !o.elegida);
  if (!fuera.length) return `Suma de sus ${ordenes.length} órdenes. Elige una o varias para ver solo esas.`;
  return `${suman.length === 1 ? 'Solo' : 'Suma de'} ${nombres(suman)}. ${fuera.length === 1 ? 'Queda' : 'Quedan'} fuera ${nombres(fuera)}.`;
}

function avisos(suman: OrdenDelMes[], indicadores: Suma['indicadores']): string[] {
  const conDatos = new Set(indicadores.flatMap((l) => l.partes.map((p) => p.reporteId)));
  const vacias = suman.filter((o) => !conDatos.has(o.reporteId));
  const abiertas = suman.filter((o) => o.estado === 'Abierto' && conDatos.has(o.reporteId));
  return [
    ...(abiertas.length ? [`Faltan entregas en ${nombres(abiertas)}: sus números pueden cambiar.`] : []),
    ...(vacias.length ? [`Sin datos todavía en ${nombres(vacias)}: no ${vacias.length === 1 ? 'suma' : 'suman'}.`] : []),
    ...suman.filter((o) => !o.alCierre).map((o) => `${o.numero} terminó antes de fin de mes: lo que se cuenta al cierre, como el total de trabajadores, no se le suma.`),
  ];
}

function Numeros({ suma, catalogo }: { suma: Suma; catalogo: Seccion[] }) {
  const [seccion, setSeccion] = useState(EXAMENES);
  const secciones = porSeccion(catalogo, suma.indicadores.map((l) => ({ ...l, partes: l.partes.map((p) => ({ columna: p.reporteId, cantidad: p.cantidad })) })));
  const actual = secciones.find((s) => s.numero === seccion) ?? secciones[0];
  const suman = suma.ordenes.filter((o) => o.elegida);
  const varias = suman.length > 1;
  return (
    <>
      <CifrasDelMes mes={suma.mes} cifras={suma.cifras} anterior={suma.anterior} />
      <div className="graficos"><Resultados resultados={suma.resultados} /><Cronicas cronicas={suma.cronicas} /></div>
      {actual && (
        <section className="grafico">
          <div className="examenes-titulo">
            <h2>Los {suma.indicadores.length} indicadores</h2>
            <label className="de-seccion"><span className="suave">Sección</span>
              <select name="seccion" value={actual.numero} onChange={(e) => setSeccion(Number(e.target.value))}>{secciones.map((s) => <option key={s.numero} value={s.numero}>{s.nombre}</option>)}</select>
            </label>
          </div>
          <Tabla
            filas={actual.filas} conTotal={varias}
            // Si es una sola, el enlace a su reporte ya está arriba.
            columnas={suman.map((o) => ({ id: o.reporteId, nombre: o.numero, ...(varias && { enlace: { a: `#/reporte/${o.reporteId}`, dice: `Ver el reporte de la orden ${o.numero}` } }) }))}
          />
        </section>
      )}
    </>
  );
}

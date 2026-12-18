import { useState } from 'react';
import { Anillo } from './Anillo';
import type { Api } from './api';
import { mesLargo } from './fechas';
import { Historial } from './Historial';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { leerCatalogo } from './recursos';
import { Revision } from './Revision';
import { Secciones, tramosDe } from './Secciones';
import { useSesion } from './sesion';
import type { Avance, Linea, Reporte, Seccion } from './tipos';
import { useDatos } from './useDatos';

const ESTADO = { Abierto: 'Faltan entregas', EnRevision: 'Por revisar', Cerrado: 'Cerrado' };
const VACIO = '—';
const numero = (valor: number | null | undefined) => valor?.toLocaleString('es-PE') ?? VACIO;

export async function abrirReporte(api: Api, id: string | number) {
  const [catalogo, reporte] = await Promise.all([leerCatalogo(api), api.leer<Reporte>(`reportes/${id}`)]);
  return { catalogo, reporte };
}

/** Junta el catálogo con lo que se sumó, por sección. */
function porSeccion(catalogo: Seccion[], { indicadores, avisos }: Reporte) {
  const lineas = new Map(indicadores.map((l) => [l.codigo, l]));
  const raros = new Set(avisos.flatMap((a) => a.codigos));
  return catalogo.map((s) => {
    const filas = s.indicadores.flatMap(({ codigo, nombre }) => { const linea = lineas.get(codigo); return linea ? [{ ...linea, nombre }] : []; });
    return { numero: s.numero, nombre: s.nombre, filas, total: filas.length, faltan: filas.filter((f) => f.total === null).length, conAviso: filas.some((f) => raros.has(f.codigo)) };
  }).filter((s) => s.total > 0);
}

export function ReporteSumado({ id }: { id: string }) {
  const { api, usuario } = useSesion();
  const { datos, error, poner, recargar } = useDatos(() => abrirReporte(api, id), [api, id]);
  const [paso, setPaso] = useState(0);
  if (!datos) return <Esperando error={error} recargar={recargar} />;

  const { catalogo, reporte } = datos;
  const secciones = porSeccion(catalogo, reporte);
  const actual = secciones[paso];
  const conDatos = reporte.indicadores.filter((l) => l.total !== null).length;
  return (
    <Marco izquierda={(
      <>
        <Anillo tramos={tramosDe(secciones, paso, setPaso)}><span className="numero">{conDatos}</span><span>de {reporte.indicadores.length} con datos</span></Anillo>
        <Secciones secciones={secciones} actual={paso} elegir={setPaso} />
      </>
    )}
    >
      <div className="contexto"><Logo empresa={reporte.empresa} /><span>{reporte.empresa.razonSocial}, {mesLargo(reporte.mes)}</span><span className="suave">{ESTADO[reporte.estado]}, orden {reporte.ordenNumero}</span></div>
      {actual && <><h1>{actual.nombre}</h1><Tabla filas={actual.filas} medicos={reporte.entregas.filter((e) => e.estado !== 'Retirada')} /></>}
      <Revision completa catalogo={catalogo} reporte={reporte} alCambiar={(nuevo) => poner({ catalogo, reporte: nuevo })} />
      <h2>Lo que se calcula con estos datos</h2>
      <dl className="calculados">{reporte.calculados.map((c) => <div key={c.nombre}><dt>{c.nombre}</dt><dd>{numero(c.valor)}{c.valor !== null && ` ${c.unidad}`}</dd></div>)}</dl>
      {usuario.rol !== 'Medico' && <Historial key={JSON.stringify(reporte.entregas) + reporte.estado} catalogo={catalogo} reporte={reporte.id} />}
    </Marco>
  );
}

function Tabla({ filas, medicos }: { filas: (Linea & { nombre: string })[]; medicos: Avance[] }) {
  const columnas = medicos.length > 1 ? medicos.map((m) => m.medico) : [];
  return (
    <div className="tabla">
      <table>
        <thead><tr><th scope="col">Indicador</th>{columnas.map((m) => <th scope="col" key={m.id}>{m.nombre}</th>)}<th scope="col">Total</th></tr></thead>
        <tbody>
          {filas.map((f) => (
            <tr key={f.codigo}>
              <th scope="row">{f.nombre}{f.partes.filter((p) => p.detalle).map((p) => <small key={p.medicoId}>{p.medico}: «{p.detalle}»</small>)}</th>
              {columnas.map((m) => <td key={m.id}>{numero(f.partes.find((p) => p.medicoId === m.id)?.cantidad)}</td>)}
              <td className="total">{numero(f.total)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

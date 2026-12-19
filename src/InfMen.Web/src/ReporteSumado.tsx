import type { Api } from './api';
import { Historial } from './Historial';
import { Esperando } from './Marco';
import { leerCatalogo } from './recursos';
import { ESTADO } from './ReporteDeEmpresa';
import { Revision } from './Revision';
import { useSesion } from './sesion';
import { Sumado } from './Sumado';
import type { LineaSumada } from './Tabla';
import type { Linea, Reporte } from './tipos';
import { useDatos } from './useDatos';

async function abrirReporte(api: Api, id: string) {
  const [catalogo, reporte] = await Promise.all([leerCatalogo(api), api.leer<Reporte>(`reportes/${id}`)]);
  return { catalogo, reporte };
}

const porMedico = ({ codigo, total, partes }: Linea): LineaSumada =>
  ({ codigo, total, partes: partes.map((p) => ({ columna: p.medicoId, cantidad: p.cantidad, nota: p.detalle && `${p.medico}: «${p.detalle}»` })) });

/** El reporte de una orden en un mes: lo que puso cada médico y la suma. */
export function ReporteSumado({ id }: { id: string }) {
  const { api, usuario } = useSesion();
  const { datos, error, poner, recargar } = useDatos(() => abrirReporte(api, id), [api, id]);
  if (!datos) return <Esperando error={error} recargar={recargar} />;

  const { catalogo, reporte } = datos;
  const supervisa = usuario.rol !== 'Medico';
  return (
    <Sumado
      catalogo={catalogo} empresa={reporte.empresa} mes={reporte.mes} estado={`${ESTADO[reporte.estado]}, orden ${reporte.ordenNumero}`}
      columnas={reporte.entregas.filter((e) => e.estado !== 'Retirada').map((e) => e.medico)} indicadores={reporte.indicadores.map(porMedico)} calculados={reporte.calculados}
      pie={supervisa && <Historial key={JSON.stringify(reporte.entregas) + reporte.estado} catalogo={catalogo} reporte={reporte.id} />}
    >
      <Revision completa reporte={reporte} alCambiar={(nuevo) => poner({ catalogo, reporte: nuevo })} />
      {supervisa && <a className="suelto" href={`#/empresa/${reporte.empresa.id}/${reporte.mes}`}>Ver el reporte de la empresa</a>}
    </Sumado>
  );
}

import type { Api } from './api';
import { Esperando } from './Marco';
import { ESTADO, OrdenesDelMes } from './OrdenesDelMes';
import { leerCatalogo } from './recursos';
import { useSesion } from './sesion';
import { Sumado } from './Sumado';
import type { ReporteDeEmpresa as Suma } from './tipos';
import { useDatos } from './useDatos';

async function abrir(api: Api, id: string, mes: string) {
  const [catalogo, suma] = await Promise.all([leerCatalogo(api), api.leer<Suma>(`reportes/empresa/${id}?mes=${mes}`)]);
  return { catalogo, suma };
}

/** La suma de las órdenes de una empresa en un mes. Solo se mira: cada orden se revisa y se cierra en su reporte. */
export function ReporteDeEmpresa({ id, mes }: { id: string; mes: string }) {
  const { api } = useSesion();
  const { datos, error, recargar } = useDatos(() => abrir(api, id, mes), [api, id, mes]);
  if (!datos) return <Esperando error={error} recargar={recargar} />;

  const { catalogo, suma: { empresa, ordenes, indicadores, calculados } } = datos;
  return (
    <Sumado
      catalogo={catalogo} empresa={empresa} mes={mes} calculados={calculados}
      columnas={ordenes.map((o) => ({ id: o.reporteId, nombre: `Orden ${o.numero}` }))}
      indicadores={indicadores.map((l) => ({ ...l, partes: l.partes.map((p) => ({ columna: p.reporteId, cantidad: p.cantidad })) }))}
    >
      {ordenes.filter((o) => !o.alCierre).map((o) => (
        <p key={o.reporteId} className="suave">La orden {o.numero} terminó antes de fin de mes: lo que se cuenta al cierre, como el total de trabajadores, no se le suma.</p>
      ))}
      <OrdenesDelMes ordenes={ordenes.map((o) => ({ numero: o.numero, texto: ESTADO[o.estado], reporteId: o.reporteId }))} />
    </Sumado>
  );
}

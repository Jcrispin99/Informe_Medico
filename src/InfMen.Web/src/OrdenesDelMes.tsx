export const ESTADO = { Abierto: 'Faltan entregas', EnRevision: 'Por revisar', Cerrado: 'Cerrado' };

/** Sin reporte, la orden todavía no se abre ese mes. */
export interface OrdenPorVer { numero: string; texto: string; reporteId?: number | undefined }

/** Las órdenes de una empresa en un mes. Se decide en el reporte de cada una. */
export function OrdenesDelMes({ ordenes }: { ordenes: OrdenPorVer[] }) {
  return (
    <div className="revision">
      {ordenes.map(({ numero, texto, reporteId }) => (
        <div key={numero} className="renglon">
          <span><strong>Orden {numero}</strong><small>{texto}</small></span>
          {reporteId && <a className="boton" href={`#/reporte/${reporteId}`} aria-label={`Ver el reporte de la orden ${numero}`}>Ver el reporte</a>}
        </div>
      ))}
    </div>
  );
}

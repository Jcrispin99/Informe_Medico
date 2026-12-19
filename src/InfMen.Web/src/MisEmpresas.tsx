import { Anillo, type Tono } from './Anillo';
import { Fila, iniciales } from './Fila';
import { dia, mesActual, mesLargo, mesPorReportar, vencio } from './fechas';
import { Esperando, Marco } from './Marco';
import { ir } from './ruta';
import { useSesion } from './sesion';
import type { EntregaResumen } from './tipos';
import { useDatos } from './useDatos';

const porEnviar = (e: EntregaResumen) => e.estado !== 'Enviada';

function estado(e: EntregaResumen): { tono: Tono; texto: string } {
  if (e.estado === 'Enviada') return { tono: 'hielo', texto: 'Enviada' };
  if (e.estado === 'Devuelta') return { tono: 'ambar', texto: 'Te la devolvieron' };
  return { tono: 'espera', texto: e.llenos ? `${e.llenos} de ${e.total}` : 'Sin empezar' };
}

function titular(pendientes: number, total: number) {
  if (!total) return 'Todavía no tienes empresas por llenar';
  if (!pendientes) return 'Ya enviaste todo';
  return pendientes === 1 ? 'Te falta enviar 1 reporte' : `Te falta enviar ${pendientes} reportes`;
}

/** Lo que falta enviar de cualquier mes y lo ya enviado del último y del actual. */
async function reunir(leer: (ruta: string) => Promise<EntregaResumen[]>) {
  const [pendientes, ultimo, actual] = await Promise.all([leer('entregas'), leer(`entregas?mes=${mesPorReportar()}`), leer(`entregas?mes=${mesActual()}`)]);
  return [...pendientes, ...[...ultimo, ...actual].filter((e) => !porEnviar(e))];
}

export function MisEmpresas() {
  const { api } = useSesion();
  const { datos: entregas, error, recargar } = useDatos(() => reunir(api.leer), [api]);
  if (!entregas) return <Esperando error={error} recargar={recargar} />;

  const pendientes = entregas.filter(porEnviar).length;
  return (
    <Marco izquierda={(
      <Anillo tramos={entregas.map((e) => ({
        id: e.id, tono: e.estado === 'Devuelta' ? 'ambar' : 'hielo', parte: porEnviar(e) ? e.llenos / e.total : 1, letras: iniciales(e.empresa.razonSocial), elegir: () => ir('entrega', e.id),
      }))}
      >
        <span className="numero">{pendientes}</span><span>por enviar</span>
      </Anillo>
    )}
    >
      <h1>{titular(pendientes, entregas.length)}</h1>
      {!entregas.length && <p className="suave">Cuando se abra un mes en tus empresas, aparecerá aquí.</p>}
      <ul className="lista">
        {entregas.map((e) => (
          <li key={e.id}>
            <Fila {...estado(e)} nombre={e.empresa.razonSocial} alElegir={() => ir('entrega', e.id)}>
              Orden {e.ordenNumero}, {mesLargo(e.mes)}{porEnviar(e) && <>, {vencio(e.limite) ? <span className="atento">venció el {dia(e.limite)}</span> : `hasta el ${dia(e.limite)}`}</>}
            </Fila>
            {e.observacion && <p className="nota">Te escribieron: «{e.observacion}»</p>}
          </li>
        ))}
      </ul>
    </Marco>
  );
}

import { Anillo, type Tono } from './Anillo';
import { Formulario } from './Formulario';
import { Fila, iniciales } from './Fila';
import { DATOS_DE_EMPRESA } from './FichaEmpresa';
import { Esperando, Marco } from './Marco';
import { ir } from './ruta';
import { useSesion } from './sesion';
import type { Empresa, EmpresaResumen } from './tipos';
import { useDatos } from './useDatos';

function estado({ activa, ordenesVigentes }: EmpresaResumen): { tono: Tono; texto: string } {
  if (!activa) return { tono: 'apagado', texto: 'Desactivada' };
  return ordenesVigentes.length ? { tono: 'hielo', texto: 'Lista' } : { tono: 'ambar', texto: 'Sin orden vigente' };
}

function titular(empresas: number, sinOrden: number) {
  if (!empresas) return 'Todavía no hay empresas';
  if (!sinOrden) return 'Todas las empresas tienen su orden vigente';
  return sinOrden === 1 ? '1 empresa no tiene orden vigente' : `${sinOrden} empresas no tienen orden vigente`;
}

/** Las empresas que se atienden. Sin una orden vigente, a una empresa no se le abre el mes. */
export function Empresas() {
  const { api } = useSesion();
  const { datos: empresas, error, recargar } = useDatos(() => api.leer<EmpresaResumen[]>('empresas'), [api]);
  if (!empresas) return <Esperando error={error} recargar={recargar} />;

  const activas = empresas.filter((e) => e.activa);
  const listas = activas.filter((e) => e.ordenesVigentes.length).length;
  return (
    <Marco izquierda={(
      <Anillo tramos={empresas.map((e) => ({ id: e.id, tono: estado(e).tono, letras: iniciales(e.razonSocial), elegir: () => ir('empresas', e.id) }))}>
        <span className="numero">{listas}<span className="de">/{activas.length}</span></span><span>con orden vigente</span>
      </Anillo>
    )}
    >
      <h1>{titular(empresas.length, activas.length - listas)}</h1>
      <div className="botones"><a className="boton principal" href="#/empresas/nueva">Agregar una empresa</a></div>
      <ul className="lista">
        {empresas.map((e) => (
          <li key={e.id}>
            <Fila {...estado(e)} nombre={e.razonSocial} alElegir={() => ir('empresas', e.id)}>
              RUC {e.ruc}{e.ordenesVigentes.map((o) => `, orden ${o.numero}, titular ${o.titular}`)}
            </Fila>
          </li>
        ))}
      </ul>
    </Marco>
  );
}

export function EmpresaNueva() {
  const { api } = useSesion();
  return (
    <Marco izquierda={null}>
      <h1>Agregar una empresa</h1>
      <p className="suave">Después le pones su logo, sus médicos y su orden de servicio.</p>
      <Formulario entradas={DATOS_DE_EMPRESA} boton="Agregar la empresa" guardar={async (valores) => ir('empresas', (await api.mandar<Empresa>('POST', 'empresas', valores)).id)} />
      <a className="suelto" href="#/empresas">Volver a las empresas</a>
    </Marco>
  );
}

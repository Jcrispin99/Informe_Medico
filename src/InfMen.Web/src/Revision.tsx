import { type FormEvent, useState } from 'react';
import { momento } from './fechas';
import { enFrase, nombresDe } from './hoja';
import { useSesion } from './sesion';
import type { Avance, Reporte, Seccion } from './tipos';
import { useAccion } from './useDatos';

const LARGO_MOTIVO = 500;

function comoVa(a: Avance) {
  const lleva = a.llenos ? `Lleva ${a.llenos} de ${a.total}.` : 'Sin empezar.';
  switch (a.estado) {
    case 'Enviada': return a.enviadaEl ? `Enviada el ${momento(a.enviadaEl)}` : 'Enviada';
    case 'Devuelta': return `Devuelta: «${a.observacion}». ${lleva}`;
    case 'Retirada': return `Fuera de este mes: «${a.observacion}»`;
    case 'Borrador': return lleva;
  }
}

const sinEnviar = ({ estado }: Avance) => estado === 'Borrador' || estado === 'Devuelta';

/** Una decisión que necesita un motivo antes de hacerse. */
interface Pregunta { texto: string; boton: string; hacer: (motivo: string) => Promise<Reporte> }
interface Accion { boton: string; aQuien: string; pregunta: Pregunta }

interface PorConfirmar { pregunta: Pregunta; ocupado: boolean; alConfirmar: (motivo: string) => void; alCancelar: () => void }

function PedirMotivo({ pregunta, ocupado, alConfirmar, alCancelar }: PorConfirmar) {
  const confirmar = (evento: FormEvent<HTMLFormElement>) => {
    evento.preventDefault();
    alConfirmar(String(new FormData(evento.currentTarget).get('motivo')));
  };
  return (
    <form className="formulario" onSubmit={confirmar}>
      <label htmlFor="motivo">{pregunta.texto}</label>
      <textarea id="motivo" name="motivo" rows={2} required maxLength={LARGO_MOTIVO} autoFocus />
      <div className="botones"><button className="boton claro" disabled={ocupado}>{pregunta.boton}</button><button type="button" className="enlace" onClick={alCancelar}>Cancelar</button></div>
    </form>
  );
}

interface Datos { catalogo: Seccion[]; reporte: Reporte; completa?: boolean; alCambiar: (reporte: Reporte) => void }

/** Los médicos, los avisos y lo que puede decidir quien supervisa. Se usa en el inicio y en el reporte completo. */
export function Revision({ catalogo, reporte, completa = false, alCambiar }: Datos) {
  const { api, usuario } = useSesion();
  const [pregunta, setPregunta] = useState<Pregunta | null>(null);
  const { ocupado, error, hacer, olvidarError } = useAccion();
  const decide = usuario.rol !== 'Medico';
  const puede = decide && !pregunta;
  const cerrado = reporte.estado === 'Cerrado';
  const ruta = `reportes/${reporte.id}`;

  const decidir = (accion: () => Promise<Reporte>) => void hacer(async () => {
    alCambiar(await accion());
    setPregunta(null);
  });

  function acciones(a: Avance): Accion[] {
    if (!decide || cerrado) return [];
    const { nombre, id: medicoId } = a.medico;
    const sobreLaEntrega = (que: string) => (motivo: string) => api.mandar<Reporte>('POST', `${ruta}/entregas/${a.id}/${que}`, { motivo });
    const devolver = { boton: 'Devolver', aQuien: `a ${nombre}`, pregunta: { texto: `¿Qué debe corregir ${nombre}?`, boton: 'Devolver', hacer: sobreLaEntrega('devolver') } };
    const incluir = { boton: 'Volver a incluir', aQuien: `a ${nombre}`, pregunta: { texto: `¿Qué debe hacer ${nombre} ahora?`, boton: 'Volver a incluir', hacer: sobreLaEntrega('devolver') } };
    const retirar = { boton: 'Retirar', aQuien: `a ${nombre}`, pregunta: { texto: `¿Por qué ${nombre} no participa este mes?`, boton: 'Retirar', hacer: sobreLaEntrega('retirar') } };
    const nombrar = {
      boton: 'Hacer titular', aQuien: `a ${nombre}`,
      pregunta: { texto: `¿Por qué ${nombre} será titular este mes?`, boton: 'Hacer titular', hacer: (motivo: string) => api.mandar<Reporte>('PUT', `${ruta}/titular`, { medicoId, motivo }) },
    };
    if (a.estado === 'Retirada') return completa ? [incluir] : [];
    return [...(a.estado === 'Enviada' ? [devolver] : []), ...(completa && !a.esTitular ? [retirar, nombrar] : [])];
  }

  return (
    <div className="revision">
      {reporte.entregas.map((a) => (
        <div key={a.id} className="renglon">
          <span><strong>{a.medico.nombre}</strong>{a.esTitular && ', titular'}<small>{comoVa(a)}</small></span>
          {acciones(a).map(({ boton, aQuien, pregunta: p }) => <button type="button" key={boton} className="boton" aria-label={`${boton} ${aQuien}`} onClick={() => { olvidarError(); setPregunta(p); }}>{boton}</button>)}
          {usuario.rol === 'Administrador' && sinEnviar(a) && <a className="boton" href={`#/entrega/${a.id}`} aria-label={`Llenar por ${a.medico.nombre}`}>Llenar</a>}
        </div>
      ))}
      {reporte.avisos.map((a) => <p key={a.regla} className="atento">{[a.mensaje, enFrase('Mira', nombresDe(catalogo, a.codigos)), ...a.explicaciones.map((e) => `En la entrega de ${e.medico} se explica: «${e.texto}»`)].join(' ')}</p>)}
      {reporte.cerradoPor && reporte.cerradoEl && <p className="suave">Lo cerró {reporte.cerradoPor} el {momento(reporte.cerradoEl)}.</p>}
      {pregunta && <PedirMotivo key={pregunta.texto} pregunta={pregunta} ocupado={ocupado} alConfirmar={(motivo) => decidir(() => pregunta.hacer(motivo))} alCancelar={() => setPregunta(null)} />}
      {error && <p role="alert" className="error">{error}</p>}
      <div className="botones">
        {puede && reporte.estado === 'EnRevision' && <button type="button" className="boton principal" disabled={ocupado} onClick={() => decidir(() => api.mandar('POST', `${ruta}/cerrar`))}>Cerrar el reporte</button>}
        {puede && cerrado && <button type="button" className="boton" onClick={() => setPregunta({ texto: '¿Por qué hay que reabrirlo?', boton: 'Reabrir', hacer: (motivo) => api.mandar('POST', `${ruta}/reabrir`, { motivo }) })}>Reabrir</button>}
        {!completa && <a className="suelto" href={`#/reporte/${reporte.id}`}>Ver el reporte completo</a>}
      </div>
    </div>
  );
}

import { type KeyboardEvent, useEffect, useRef, useState, useSyncExternalStore } from 'react';
import { Anillo } from './Anillo';
import type { Api } from './api';
import { Campo } from './Campo';
import { Cuaderno } from './cuaderno';
import { hora, mesLargo, nombreDeMes, moverMes } from './fechas';
import { armarHoja, llenos, loQueFalta } from './hoja';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { leerCatalogo } from './recursos';
import { Secciones, tramosDe } from './Secciones';
import { useSesion } from './sesion';
import type { Entrega, Seccion } from './tipos';
import { useDatos } from './useDatos';

async function abrir(api: Api, id: string) {
  const [catalogo, entrega] = await Promise.all([leerCatalogo(api), api.leer<Entrega>(`entregas/${id}`)]);
  return { catalogo, cuaderno: new Cuaderno(api, entrega) };
}

export function Llenar({ id }: { id: string }) {
  const { api } = useSesion();
  const { datos, error, recargar } = useDatos(() => abrir(api, id), [api, id]);
  return datos ? <Hoja {...datos} /> : <Esperando error={error} recargar={recargar} />;
}

/** Guarda al irse de la pantalla y avisa si se cierra la ventana con algo sin guardar. */
function useNoPerderNada(cuaderno: Cuaderno) {
  useEffect(() => {
    const avisar = (evento: BeforeUnloadEvent) => { if (cuaderno.pendiente) evento.preventDefault(); };
    addEventListener('beforeunload', avisar);
    return () => {
      removeEventListener('beforeunload', avisar);
      void cuaderno.guardar();
    };
  }, [cuaderno]);
}

/** Administración llena por un médico; cada médico, solo lo suyo. */
const usePorOtro = () => useSesion().usuario.rol === 'Administrador';

/** De quién es la entrega, si no es de quien la llena, y qué hay que corregir. */
function Notas({ entrega }: { entrega: Entrega }) {
  const porOtro = usePorOtro();
  return (
    <>
      {porOtro && <p className="suave">Llenas por {entrega.medico}. Cada cambio queda en el historial a tu nombre.</p>}
      {entrega.observacion && <p className="aviso">{porOtro ? 'Devuelta' : 'Te la devolvieron'}: «{entrega.observacion}»</p>}
    </>
  );
}

/** El pie de la hoja: qué falta para enviar, o qué pasa después de enviar. */
function QueSigue({ enviada, falta, ir }: { enviada: boolean; falta: ReturnType<typeof loQueFalta>; ir: (seccion: number, enfocar: string) => void }) {
  const porOtro = usePorOtro();
  if (enviada) return <p className="suave">Enviado. {porOtro ? 'Para corregir algo, devuélvelo desde el reporte.' : 'Si hay algo que corregir, te lo devolverán con una nota.'}</p>;
  return falta && <p className="suave">{falta.texto} <button type="button" className="enlace" onClick={() => ir(falta.seccion, '[data-falta]')}>Ir al primero</button></p>;
}

/** Con Enter se pasa al campo siguiente, como en una planilla. */
function alTeclear(evento: KeyboardEvent<HTMLDivElement>) {
  if (evento.key !== 'Enter' || !(evento.target as HTMLElement).matches('.cantidad')) return;
  evento.preventDefault();
  const paradas = [...evento.currentTarget.querySelectorAll<HTMLElement>('.cantidad, .seguir')];
  paradas[paradas.indexOf(evento.target as HTMLElement) + 1]?.focus();
}

function Hoja({ catalogo, cuaderno }: { catalogo: Seccion[]; cuaderno: Cuaderno }) {
  const { entrega, escritos, explicaciones, ocupado, guardadoEl, error } = useSyncExternalStore(cuaderno.suscribir, cuaderno.leer);
  const hoja = armarHoja(catalogo, entrega, escritos);
  const falta = loQueFalta(hoja, explicaciones);
  const enviada = entrega.estado === 'Enviada';

  const [paso, setPaso] = useState(() => falta?.seccion ?? 0);
  const trabajo = useRef<HTMLDivElement>(null);
  const porEnfocar = useRef('');
  useNoPerderNada(cuaderno);
  useEffect(() => {
    if (porEnfocar.current) trabajo.current?.querySelector<HTMLElement>(porEnfocar.current)?.focus();
    porEnfocar.current = '';
  });

  const actual = hoja[paso];
  if (!actual) return <Esperando error="No hay nada que llenar en esta entrega." recargar={() => history.back()} />;

  const ir = (i: number, enfocar = '') => { porEnfocar.current = enfocar; setPaso(i); };
  const siguiente = hoja[paso + 1];
  const secciones = hoja.map((s) => ({ ...s, total: s.filas.length }));

  return (
    <Marco izquierda={(
      <>
        <Anillo tramos={tramosDe(secciones, paso, ir)}><span className="numero">{llenos(hoja)}</span><span>de {entrega.total} llenos</span></Anillo>
        <Secciones secciones={secciones} actual={paso} elegir={ir} />
      </>
    )}
    >
      <div ref={trabajo} className="hoja" onKeyDown={alTeclear} onBlur={() => void cuaderno.guardar()}>
        <div className="contexto">
          <Logo empresa={entrega.empresa} /><span>{entrega.empresa.razonSocial}, {mesLargo(entrega.mes)}</span>
          <span role="status" className="suave">{guardadoEl && !error && `Guardado a las ${hora(guardadoEl)}`}</span>
        </div>
        <Notas entrega={entrega} />
        <div className="titulo">
          <h1>{actual.nombre}</h1>
          {!enviada && actual.filas.some((f) => f.falta === 'cantidad') && <button type="button" className="boton atento" disabled={ocupado} onClick={() => void cuaderno.sinActividad(actual.numero)}>Poner 0 en lo vacío</button>}
        </div>
        <div className="campos">
          {actual.filas.map((fila) => (
            <Campo
              key={fila.codigo} fila={fila} mes={nombreDeMes(moverMes(entrega.mes, -1)).slice(0, 3)} bloqueado={enviada} explicaciones={explicaciones}
              alEscribir={(escrito) => cuaderno.escribir(fila.codigo, escrito)} alExplicar={(regla, texto) => cuaderno.explicar(regla, texto)}
            />
          ))}
        </div>
        {error && <p role="alert" className="error">{error}</p>}
        <div className="botones">
          <button type="button" className="boton claro seguir" onClick={() => ir(siguiente ? paso + 1 : 0, '.cantidad')}>{siguiente ? `Siguiente: ${siguiente.nombre}` : 'Volver a la primera sección'}</button>
          {!enviada && <button type="button" className="boton principal" disabled={ocupado || falta !== null} onClick={() => void cuaderno.enviar()}>{ocupado ? 'Un momento…' : 'Enviar a revisión'}</button>}
        </div>
        <QueSigue enviada={enviada} falta={falta} ir={ir} />
        <p><a className="suelto" href={`#/reporte/${entrega.reporteId}`}>Ver el reporte sumado de la empresa</a></p>
      </div>
    </Marco>
  );
}

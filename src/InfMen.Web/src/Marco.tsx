import type { ReactNode } from 'react';
import { useRuta } from './ruta';
import { useSesion } from './sesion';
import type { Rol } from './tipos';

const CARGO = { Medico: 'medicina ocupacional', Supervisor: 'supervisión', Administrador: 'administración' };

const MES = { nombre: 'Mes', ruta: '#/', pantallas: ['', 'mes', 'reporte', 'empresa', 'entrega'] };
const EMPRESAS = { nombre: 'Empresas', ruta: '#/empresas', pantallas: ['empresas'] };
const USUARIOS = { nombre: 'Usuarios', ruta: '#/usuarios', pantallas: ['usuarios'] };
/** A dónde puede ir cada quien, y qué pantallas son de cada lugar. */
const LUGARES = { Medico: [], Supervisor: [MES, EMPRESAS], Administrador: [MES, EMPRESAS, USUARIOS] };

/** Toda pantalla con sesión: el anillo a la izquierda y el trabajo a la derecha. Lo que vale para los dos va arriba. */
export function Marco({ arriba, izquierda, children }: { arriba?: ReactNode; izquierda: ReactNode; children: ReactNode }) {
  const { usuario, salir } = useSesion();
  return (
    <div className="pantalla">
      <header className="cabecera">
        <a className="marca" href="#/">InfMen</a>
        <Lugares rol={usuario.rol} />
        <span className="quien">{usuario.nombre}, {CARGO[usuario.rol]}</span>
        <a href="#/clave">Cambiar clave</a>
        <button type="button" className="enlace" onClick={() => salir()}>Salir</button>
      </header>
      {arriba && <div className="arriba">{arriba}</div>}
      <div className="lado">{izquierda}</div>
      <main className="trabajo">{children}</main>
    </div>
  );
}

function Lugares({ rol }: { rol: Rol }) {
  const [pantalla = ''] = useRuta();
  const lugares = LUGARES[rol];
  return lugares.length > 0 && <nav aria-label="Lugares" className="lugares">{lugares.map((l) => <a key={l.nombre} href={l.ruta} aria-current={l.pantallas.includes(pantalla) ? 'page' : undefined}>{l.nombre}</a>)}</nav>;
}

/** Mientras llegan los datos, o si no llegaron. */
export function Esperando({ error, recargar }: { error: string; recargar: () => void }) {
  return (
    <Marco izquierda={null}>
      {error ? (
        <div className="aviso" role="alert"><p>{error}</p><button type="button" className="boton" onClick={recargar}>Volver a intentar</button></div>
      ) : <p role="status" className="suave">Cargando…</p>}
    </Marco>
  );
}

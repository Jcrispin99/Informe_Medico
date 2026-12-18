import type { ReactNode } from 'react';
import { useRuta } from './ruta';
import { useSesion } from './sesion';

const CARGO = { Medico: 'medicina ocupacional', Supervisor: 'supervisión', Administrador: 'administración' };

/** A dónde puede ir la administración, y qué pantallas son de cada lugar. */
const LUGARES = [{ nombre: 'Mes', ruta: '#/', pantallas: ['', 'mes', 'reporte'] }, { nombre: 'Empresas', ruta: '#/empresas', pantallas: ['empresas'] }, { nombre: 'Usuarios', ruta: '#/usuarios', pantallas: ['usuarios'] }];

/** Toda pantalla con sesión: el anillo a la izquierda y el trabajo a la derecha. */
export function Marco({ izquierda, children }: { izquierda: ReactNode; children: ReactNode }) {
  const { usuario, salir } = useSesion();
  return (
    <div className="pantalla">
      <header className="cabecera">
        <a className="marca" href="#/">InfMen</a>
        {usuario.rol === 'Administrador' && <Lugares />}
        <span className="quien">{usuario.nombre}, {CARGO[usuario.rol]}</span>
        <a href="#/clave">Cambiar clave</a>
        <button type="button" className="enlace" onClick={() => salir()}>Salir</button>
      </header>
      <div className="lado">{izquierda}</div>
      <main className="trabajo">{children}</main>
    </div>
  );
}

function Lugares() {
  const [pantalla = ''] = useRuta();
  return <nav aria-label="Lugares" className="lugares">{LUGARES.map((l) => <a key={l.nombre} href={l.ruta} aria-current={l.pantallas.includes(pantalla) ? 'page' : undefined}>{l.nombre}</a>)}</nav>;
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

import { useState } from 'react';
import { Anillo } from './Anillo';
import { Fila, iniciales } from './Fila';
import { type Entrada, Formulario } from './Formulario';
import { Esperando, Marco } from './Marco';
import { useSesion } from './sesion';
import type { Cuenta, Rol } from './tipos';
import { useAccion, useDatos } from './useDatos';

const QUE_HACE: Record<Rol, string> = { Medico: 'Medicina ocupacional', Supervisor: 'Supervisión', Administrador: 'Administración' };
const AYUDA_CLAVE = 'Al menos 12 caracteres. Dásela en persona y pídele que la cambie al entrar.';

const datosDe = (rol: Rol, cuenta?: Cuenta): Entrada<'nombre' | 'correo' | 'colegiatura'>[] => [
  { nombre: 'nombre', etiqueta: 'Nombre', valor: cuenta?.nombre ?? null },
  { nombre: 'correo', etiqueta: 'Correo', tipo: 'email', valor: cuenta?.correo ?? null, ayuda: 'Con él entra al sistema.' },
  ...(rol === 'Medico' ? [{ nombre: 'colegiatura' as const, etiqueta: 'Colegiatura', opcional: true, valor: cuenta?.colegiatura ?? null }] : []),
];

/** Quién puede entrar y qué hace. */
export function Usuarios() {
  const { api } = useSesion();
  const { datos: cuentas, error, poner, recargar } = useDatos(() => api.leer<Cuenta[]>('usuarios'), [api]);
  const [elegida, setElegida] = useState<number | 'nueva' | null>(null);
  if (!cuentas) return <Esperando error={error} recargar={recargar} />;

  const conAcceso = cuentas.filter((c) => c.activo).length;
  const alternar = (id: number) => setElegida((actual) => (actual === id ? null : id));
  const agregar = (nueva: Cuenta) => { poner([...cuentas, nueva].sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'))); setElegida(null); };
  return (
    <Marco izquierda={(
      <Anillo tramos={cuentas.map((c) => ({ id: c.id, tono: c.activo ? 'hielo' : 'apagado', letras: iniciales(c.nombre), esta: c.id === elegida, elegir: () => alternar(c.id) }))}>
        <span className="numero">{conAcceso}</span><span>con acceso</span>
      </Anillo>
    )}
    >
      <h1>{conAcceso === 1 ? '1 persona puede entrar' : `${conAcceso} personas pueden entrar`}</h1>
      {elegida === 'nueva'
        ? <Crear alCrear={agregar} cancelar={() => setElegida(null)} />
        : <div className="botones"><button type="button" className="boton principal" onClick={() => setElegida('nueva')}>Crear un usuario</button></div>}
      <ul className="lista">
        {cuentas.map((c) => (
          <li key={c.id} className={c.id === elegida ? 'abierta' : undefined}>
            <Fila tono={c.activo ? 'hielo' : 'apagado'} nombre={c.nombre} texto={c.activo ? QUE_HACE[c.rol] : 'Sin acceso'} abierta={c.id === elegida} alElegir={() => alternar(c.id)}>{c.correo}</Fila>
            {c.id === elegida && <div className="dentro"><Corregir cuenta={c} alCambiar={(nueva) => poner(cuentas.map((x) => (x.id === nueva.id ? nueva : x)))} /></div>}
          </li>
        ))}
      </ul>
    </Marco>
  );
}

function Crear({ alCrear, cancelar }: { alCrear: (cuenta: Cuenta) => void; cancelar: () => void }) {
  const { api } = useSesion();
  const [rol, setRol] = useState<Rol>('Medico');
  const roles = Object.entries(QUE_HACE).map(([valor, texto]) => ({ valor, texto }));
  return (
    <Formulario
      entradas={[
        { nombre: 'rol', etiqueta: 'Qué hará', valor: rol, opciones: roles, alElegir: (valor) => setRol(valor as Rol), ayuda: 'No se puede cambiar después.' },
        ...datosDe(rol), { nombre: 'clave', etiqueta: 'Clave inicial', ayuda: AYUDA_CLAVE },
      ]}
      boton="Crear" cancelar={cancelar} guardar={async (valores) => alCrear(await api.mandar<Cuenta>('POST', 'usuarios', valores))}
    />
  );
}

function Corregir({ cuenta, alCambiar }: { cuenta: Cuenta; alCambiar: (cuenta: Cuenta) => void }) {
  const { api, usuario } = useSesion();
  const { ocupado, error, hacer } = useAccion();
  const [abierto, setAbierto] = useState<'clave' | 'acceso' | null>(null);
  const [aviso, setAviso] = useState('');
  const { nombre, correo, colegiatura, activo } = cuenta;
  const guardar = async (cambios: object) => alCambiar(await api.mandar<Cuenta>('PUT', `usuarios/${cuenta.id}`, { nombre, correo, colegiatura, activo, ...cambios }));
  const cerrar = () => setAbierto(null);

  if (abierto === 'clave') {
    return (
      <Formulario
        entradas={[{ nombre: 'clave', etiqueta: 'Clave nueva', ayuda: AYUDA_CLAVE }]} boton="Cambiar la clave" cancelar={cerrar}
        guardar={async (valores) => { await api.mandar('PUT', `usuarios/${cuenta.id}/clave`, valores); setAviso(`Listo. Dale la clave nueva a ${nombre}.`); cerrar(); }}
      />
    );
  }
  if (abierto === 'acceso') {
    return <Formulario entradas={[]} boton="Sí, quitar el acceso" cancelar={cerrar} guardar={async () => { await guardar({ activo: false }); cerrar(); }}><p>{nombre} ya no podrá entrar. Lo que hizo se conserva.</p></Formulario>;
  }
  return (
    <>
      <Formulario entradas={datosDe(cuenta.rol, cuenta)} boton="Guardar los cambios" guardar={guardar} />
      {aviso && <p role="status">{aviso}</p>}
      {error && <p role="alert" className="error">{error}</p>}
      <div className="botones">
        <button type="button" className="boton" onClick={() => setAbierto('clave')}>Poner una clave nueva</button>
        {activo && correo !== usuario.correo && <button type="button" className="boton" onClick={() => setAbierto('acceso')}>Quitar el acceso</button>}
        {!activo && <button type="button" className="boton atento" disabled={ocupado} onClick={() => void hacer(() => guardar({ activo: true }))}>Devolver el acceso</button>}
      </div>
    </>
  );
}

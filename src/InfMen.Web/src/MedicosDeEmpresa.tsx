import { useState } from 'react';
import { claveParaDar, datosDeCuenta } from './cuentas';
import { rango } from './fechas';
import type { Cambiar } from './FichaEmpresa';
import { type Entrada, Formulario } from './Formulario';
import { useSesion } from './sesion';
import type { Asignacion, Empresa, Medico, Orden } from './tipos';

const fechas = (asignacion?: Asignacion): Entrada<'desde' | 'hasta'>[] => [
  { nombre: 'desde', etiqueta: 'Atiende desde', tipo: 'date', opcional: true, valor: asignacion?.desde ?? null, ayuda: 'Déjalo vacío si atiende siempre.' },
  { nombre: 'hasta', etiqueta: 'Hasta', tipo: 'date', opcional: true, valor: asignacion?.hasta ?? null, ayuda: 'Déjalo vacío mientras siga atendiendo a la empresa.' },
];

interface Datos { empresa: Empresa; medicos: Medico[]; cambiar: Cambiar; alCrearMedico: (medico: Medico) => void }

/** Quién atiende a la empresa y, si hace falta, solo en qué órdenes y entre qué fechas. Cada mes, quien atendió una orden tiene una entrega en ella. */
export function MedicosDeEmpresa({ empresa, medicos, cambiar, alCrearMedico }: Datos) {
  const [abierto, setAbierto] = useState<string | null>(null);
  const cerrar = () => setAbierto(null);
  const queAtiende = ({ ordenes }: Asignacion) => (ordenes.length ? `Solo ${empresa.ordenes.filter((o) => ordenes.includes(o.id)).map((o) => o.numero).join(', ')}` : 'Todas las órdenes');
  return (
    <>
      <p className="suave">Cada mes, quien atendió al menos un día recibe su parte del reporte de cada orden que atiende.</p>
      <ul className="lista">
        {empresa.medicos.map((a) => (
          <li key={a.id} className="parte">
            <div className="renglon">
              <span><strong>{a.medico.nombre}</strong>{!a.medico.activo && <span className="atento">, sin acceso</span>}<small>{rango(a.desde, a.hasta)}</small>{empresa.ordenes.length > 0 && <small>{queAtiende(a)}</small>}</span>
              <button type="button" className="boton" aria-label={`Cambiar fechas y órdenes de ${a.medico.nombre}`} onClick={() => setAbierto(`cambiar ${a.id}`)}>Cambiar</button>
              <button type="button" className="boton" aria-label={`Quitar a ${a.medico.nombre}`} onClick={() => setAbierto(`quitar ${a.id}`)}>Quitar</button>
            </div>
            {abierto === `cambiar ${a.id}` && (
              <QueAtiende asignacion={a} ordenes={empresa.ordenes} cancelar={cerrar} guardar={async (datos) => { await cambiar('PUT', `/medicos/${a.id}`, datos); cerrar(); }} />
            )}
            {abierto === `quitar ${a.id}` && (
              <Formulario entradas={[]} boton="Sí, quitar" cancelar={cerrar} guardar={async () => { await cambiar('DELETE', `/medicos/${a.id}`); cerrar(); }}>
                <p>Quita a {a.medico.nombre} solo si lo asignaste por error. Si dejó de atender a la empresa, ponle fecha de fin.</p>
              </Formulario>
            )}
          </li>
        ))}
      </ul>
      <MasMedicos abierto={abierto} abrir={setAbierto} ordenes={empresa.ordenes} medicos={medicos} cambiar={cambiar} alCrearMedico={alCrearMedico} />
    </>
  );
}

interface DeAsignacion {
  /** La que se cambia. Para una nueva, se elige al médico. */
  asignacion?: Asignacion; medico?: Entrada<'medicoId'>;
  ordenes: Orden[]; cancelar: () => void; guardar: (datos: object) => Promise<void>;
}

/** Las fechas y las órdenes de un médico. */
function QueAtiende({ asignacion, medico, ordenes, cancelar, guardar }: DeAsignacion) {
  // Vacío son todas: no hay forma de que no atienda ninguna.
  const [solo, setSolo] = useState(asignacion?.ordenes ?? []);
  const alternar = (id: number) => setSolo(solo.includes(id) ? solo.filter((o) => o !== id) : [...solo, id]);
  return (
    <Formulario
      entradas={[...(medico ? [medico] : []), ...fechas(asignacion)]} boton={asignacion ? 'Guardar los cambios' : 'Asignar'} cancelar={cancelar}
      guardar={({ medicoId, ...resto }) => guardar({ medicoId: asignacion?.medico.id ?? Number(medicoId), ...resto, ordenes: solo })}
      pie={ordenes.length > 0 && (
        <fieldset className="opciones">
          <legend>Órdenes que atiende</legend>
          <label><input type="checkbox" checked={!solo.length} onChange={() => setSolo([])} />Todas, también las que se agreguen después</label>
          {ordenes.map((o) => <label key={o.id}><input type="checkbox" checked={solo.includes(o.id)} onChange={() => alternar(o.id)} />{o.numero}</label>)}
          {asignacion && <small>Los meses ya abiertos no cambian. Si ya no le toca uno, retíralo desde ese reporte.</small>}
        </fieldset>
      )}
    />
  );
}

interface Mas extends Pick<Datos, 'medicos' | 'cambiar' | 'alCrearMedico'> { ordenes: Orden[]; abierto: string | null; abrir: (cual: string | null) => void }

/** Asignar a un médico. Si todavía no tiene cuenta, se crea aquí mismo y queda elegido. */
function MasMedicos({ ordenes, abierto, abrir, medicos, cambiar, alCrearMedico }: Mas) {
  const { api } = useSesion();
  const [recien, setRecien] = useState<number | null>(null);
  const cerrar = () => { abrir(null); setRecien(null); };

  if (abierto === 'asignar') {
    const medico = { nombre: 'medicoId' as const, etiqueta: 'Médico', valor: recien, opciones: medicos.map((m) => ({ valor: m.id, texto: m.nombre })) };
    return <QueAtiende key="asignar" medico={medico} ordenes={ordenes} cancelar={cerrar} guardar={async (datos) => { await cambiar('POST', '/medicos', datos); cerrar(); }} />;
  }
  if (abierto === 'crear') {
    const crear = async (valores: object) => {
      const medico = await api.mandar<Medico>('POST', 'medicos', valores);
      alCrearMedico(medico);
      setRecien(medico.id);
      abrir('asignar');
    };
    return <Formulario key="crear" entradas={[...datosDeCuenta('Medico'), claveParaDar('Clave inicial')]} boton="Crear" cancelar={cerrar} guardar={crear} />;
  }
  return (
    <>
      {medicos.length === 0 && <p>Todavía no hay médicos con acceso.</p>}
      <div className="botones">
        {medicos.length > 0 && <button type="button" className="boton principal" onClick={() => abrir('asignar')}>Asignar un médico</button>}
        <button type="button" className={`boton ${medicos.length > 0 ? '' : 'principal'}`} onClick={() => abrir('crear')}>Crear un médico</button>
      </div>
    </>
  );
}

import { useState } from 'react';
import { claveParaDar, datosDeCuenta } from './cuentas';
import { rango } from './fechas';
import type { Cambiar } from './FichaEmpresa';
import { type Entrada, Formulario } from './Formulario';
import { useSesion } from './sesion';
import type { Asignacion, Empresa, Medico } from './tipos';

const fechas = (asignacion?: Asignacion): Entrada<'desde' | 'hasta'>[] => [
  { nombre: 'desde', etiqueta: 'Atiende desde', tipo: 'date', opcional: true, valor: asignacion?.desde ?? null, ayuda: 'Déjalo vacío si atiende siempre.' },
  { nombre: 'hasta', etiqueta: 'Hasta', tipo: 'date', opcional: true, valor: asignacion?.hasta ?? null, ayuda: 'Déjalo vacío mientras siga atendiendo a la empresa.' },
];

interface Datos { empresa: Empresa; medicos: Medico[]; cambiar: Cambiar; alCrearMedico: (medico: Medico) => void }

/** Quién atiende a la empresa y, si hace falta, entre qué fechas. Cada mes se abre una entrega por cada médico que la atendió. */
export function MedicosDeEmpresa({ empresa, medicos, cambiar, alCrearMedico }: Datos) {
  const [abierto, setAbierto] = useState<string | null>(null);
  const cerrar = () => setAbierto(null);
  return (
    <>
      <p className="suave">Cada mes, quien atendió a la empresa al menos un día recibe su parte del reporte.</p>
      <ul className="lista">
        {empresa.medicos.map((a) => (
          <li key={a.id} className="parte">
            <div className="renglon">
              <span><strong>{a.medico.nombre}</strong>{!a.medico.activo && <span className="atento">, sin acceso</span>}<small>{rango(a.desde, a.hasta)}</small></span>
              <button type="button" className="boton" aria-label={`Cambiar las fechas de ${a.medico.nombre}`} onClick={() => setAbierto(`cambiar ${a.id}`)}>Cambiar fechas</button>
              <button type="button" className="boton" aria-label={`Quitar a ${a.medico.nombre}`} onClick={() => setAbierto(`quitar ${a.id}`)}>Quitar</button>
            </div>
            {abierto === `cambiar ${a.id}` && (
              <Formulario entradas={fechas(a)} boton="Guardar las fechas" cancelar={cerrar} guardar={async (valores) => { await cambiar('PUT', `/medicos/${a.id}`, { medicoId: a.medico.id, ...valores }); cerrar(); }} />
            )}
            {abierto === `quitar ${a.id}` && (
              <Formulario entradas={[]} boton="Sí, quitar" cancelar={cerrar} guardar={async () => { await cambiar('DELETE', `/medicos/${a.id}`); cerrar(); }}>
                <p>Quita a {a.medico.nombre} solo si lo asignaste por error. Si dejó de atender a la empresa, ponle fecha de fin.</p>
              </Formulario>
            )}
          </li>
        ))}
      </ul>
      <MasMedicos abierto={abierto} abrir={setAbierto} medicos={medicos} cambiar={cambiar} alCrearMedico={alCrearMedico} />
    </>
  );
}

interface Mas extends Pick<Datos, 'medicos' | 'cambiar' | 'alCrearMedico'> { abierto: string | null; abrir: (cual: string | null) => void }

/** Asignar a un médico. Si todavía no tiene cuenta, se crea aquí mismo y queda elegido. */
function MasMedicos({ abierto, abrir, medicos, cambiar, alCrearMedico }: Mas) {
  const { api } = useSesion();
  const [recien, setRecien] = useState<number | null>(null);
  const cerrar = () => { abrir(null); setRecien(null); };

  if (abierto === 'asignar') {
    return (
      <Formulario
        key="asignar"
        entradas={[{ nombre: 'medicoId', etiqueta: 'Médico', valor: recien, opciones: medicos.map((m) => ({ valor: m.id, texto: m.nombre })) }, ...fechas()]}
        boton="Asignar" cancelar={cerrar} guardar={async ({ medicoId, ...resto }) => { await cambiar('POST', '/medicos', { medicoId: Number(medicoId), ...resto }); cerrar(); }}
      />
    );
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

import { useState } from 'react';
import { rango } from './fechas';
import type { Cambiar } from './FichaEmpresa';
import { type Entrada, Formulario } from './Formulario';
import { useSesion } from './sesion';
import type { Asignacion, Empresa, Medico } from './tipos';

const fechas = (asignacion?: Asignacion): Entrada<'desde' | 'hasta'>[] => [
  { nombre: 'desde', etiqueta: 'Atiende desde', tipo: 'date', valor: asignacion?.desde ?? null },
  { nombre: 'hasta', etiqueta: 'Hasta', tipo: 'date', opcional: true, valor: asignacion?.hasta ?? null, ayuda: 'Déjalo vacío mientras siga atendiendo a la empresa.' },
];

/** Quién atiende a la empresa y desde cuándo. Cada mes se abre una entrega por cada médico que la atendió. */
export function MedicosDeEmpresa({ empresa, medicos, cambiar }: { empresa: Empresa; medicos: Medico[]; cambiar: Cambiar }) {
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
      {abierto === 'nuevo' && (
        <Formulario
          entradas={[{ nombre: 'medicoId', etiqueta: 'Médico', opciones: medicos.map((m) => ({ valor: m.id, texto: m.nombre })) }, ...fechas()]}
          boton="Asignar" cancelar={cerrar} guardar={async ({ medicoId, ...resto }) => { await cambiar('POST', '/medicos', { medicoId: Number(medicoId), ...resto }); cerrar(); }}
        />
      )}
      {abierto !== 'nuevo' && (
        <div className="botones">
          {medicos.length > 0
            ? <button type="button" className="boton principal" onClick={() => setAbierto('nuevo')}>Asignar un médico</button>
            : <SinMedicos />}
        </div>
      )}
    </>
  );
}

/** Las cuentas las crea administración. */
function SinMedicos() {
  const { usuario } = useSesion();
  return usuario.rol === 'Administrador'
    ? <><p>Todavía no hay médicos con acceso.</p><a className="boton principal" href="#/usuarios">Crear un médico</a></>
    : <p>Todavía no hay médicos con acceso. Pide a administración que cree la cuenta del médico.</p>;
}

import { type ChangeEvent, useState } from 'react';
import { Anillo } from './Anillo';
import type { Api, Metodo } from './api';
import { conOtro } from './cuentas';
import { DOCUMENTO, EDIFICIO, ESTETOSCOPIO, IMAGEN } from './dibujos';
import { vigente } from './fechas';
import { type Entrada, Formulario } from './Formulario';
import { Logo } from './Logo';
import { Esperando, Marco } from './Marco';
import { MedicosDeEmpresa } from './MedicosDeEmpresa';
import { OrdenesDeEmpresa } from './OrdenesDeEmpresa';
import { subirLogo } from './recursos';
import { Indice } from './Secciones';
import { useSesion } from './sesion';
import type { Empresa, Medico } from './tipos';
import { useAccion, useDatos } from './useDatos';

type Dato = 'ruc' | 'razonSocial' | 'nombreComercial' | 'direccion' | 'correo' | 'telefono' | 'contacto';
export const DATOS_DE_EMPRESA: Entrada<Dato>[] = [
  { nombre: 'ruc', etiqueta: 'RUC' },
  { nombre: 'razonSocial', etiqueta: 'Razón social' },
  { nombre: 'nombreComercial', etiqueta: 'Nombre comercial', opcional: true },
  { nombre: 'direccion', etiqueta: 'Dirección', opcional: true },
  { nombre: 'correo', etiqueta: 'Correo', tipo: 'email', opcional: true },
  { nombre: 'telefono', etiqueta: 'Teléfono', tipo: 'tel', opcional: true },
  { nombre: 'contacto', etiqueta: 'Persona de contacto', opcional: true },
];

/** Cambia una parte de la empresa y muestra cómo quedó. La ruta es la que sigue a «empresas/ID». */
export type Cambiar = (metodo: Metodo, ruta: string, datos?: unknown) => Promise<void>;

function partesDe({ activa, tieneLogo, medicos, ordenes }: Empresa) {
  const conMedico = medicos.some((m) => m.medico.activo && vigente(m.desde, m.hasta));
  const vigentes = ordenes.filter((o) => vigente(o.fechaContratacion, o.fechaFin));
  const conOrden = vigentes.length > 0 && vigentes.every((o) => o.titular);
  return [
    { nombre: 'Datos', icono: EDIFICIO, lista: activa, nota: activa ? 'Listo' : 'Desactivada', atento: !activa },
    { nombre: 'Logo', icono: IMAGEN, lista: tieneLogo, nota: tieneLogo ? 'Listo' : 'Sin logo', atento: false },
    { nombre: 'Órdenes de servicio', icono: DOCUMENTO, lista: conOrden, nota: conOrden ? 'Listo' : vigentes.length ? 'Falta un titular' : 'Ninguna vigente', atento: !conOrden },
    { nombre: 'Médicos', icono: ESTETOSCOPIO, lista: conMedico, nota: conMedico ? 'Listo' : 'Ninguno hoy', atento: !conMedico },
  ];
}

async function abrir(api: Api, id: string) {
  const [empresa, medicos] = await Promise.all([api.leer<Empresa>(`empresas/${id}`), api.leer<Medico[]>('medicos')]);
  return { empresa, medicos };
}

export function FichaEmpresa({ id }: { id: string }) {
  const { api } = useSesion();
  const { datos, error, poner, recargar } = useDatos(() => abrir(api, id), [api, id]);
  return datos ? <Ficha {...datos} alCambiar={(empresa) => poner({ ...datos, empresa })} alCrearMedico={(medico) => poner({ ...datos, medicos: conOtro(datos.medicos, medico) })} /> : <Esperando error={error} recargar={recargar} />;
}

function Ficha({ empresa, medicos, alCambiar, alCrearMedico }: { empresa: Empresa; medicos: Medico[]; alCambiar: (empresa: Empresa) => void; alCrearMedico: (medico: Medico) => void }) {
  const { api } = useSesion();
  const [logos, setLogos] = useState(0);
  const partes = partesDe(empresa);
  // Abre en lo primero que le falta.
  const [paso, setPaso] = useState(() => Math.max(0, partes.findIndex((p) => p.atento)));

  const cambiar: Cambiar = async (metodo, ruta, datos) => alCambiar(await api.mandar<Empresa>(metodo, `empresas/${empresa.id}${ruta}`, datos));
  const subir = async (archivo: File) => {
    await subirLogo(api, String(empresa.id), archivo);
    setLogos((n) => n + 1);
    alCambiar({ ...empresa, tieneLogo: true });
  };
  return (
    <Marco izquierda={(
      <>
        <Anillo tramos={partes.map((p, i) => ({ id: i, tono: p.lista ? 'hielo' : p.atento ? 'ambar' : 'espera', icono: p.icono, esta: i === paso, elegir: () => setPaso(i) }))}>
          <span className="numero">{partes.filter((p) => p.lista).length}<span className="de">/{partes.length}</span></span><span>partes listas</span>
        </Anillo>
        <Indice nombre="Partes de la ficha" puntos={partes} actual={paso} elegir={setPaso} />
      </>
    )}
    >
      <div className="contexto">{empresa.tieneLogo && <Logo key={logos} empresa={empresa} />}<span>{empresa.razonSocial}, RUC {empresa.ruc}</span></div>
      <h1>{partes[paso]?.nombre}</h1>
      {paso === 0 && <DatosDeEmpresa empresa={empresa} cambiar={cambiar} />}
      {paso === 1 && <PonerLogo subir={subir} />}
      {paso === 2 && <OrdenesDeEmpresa empresa={empresa} cambiar={cambiar} />}
      {paso === 3 && <MedicosDeEmpresa empresa={empresa} medicos={medicos} cambiar={cambiar} alCrearMedico={alCrearMedico} />}
    </Marco>
  );
}

function DatosDeEmpresa({ empresa, cambiar }: { empresa: Empresa; cambiar: Cambiar }) {
  const [pregunta, setPregunta] = useState(false);
  const { ocupado, error, hacer } = useAccion();
  const activar = async (activa: boolean) => {
    await cambiar('PUT', '', { ...Object.fromEntries(DATOS_DE_EMPRESA.map(({ nombre }) => [nombre, empresa[nombre]])), activa });
    setPregunta(false);
  };
  return (
    <>
      <Formulario entradas={DATOS_DE_EMPRESA.map((e) => ({ ...e, valor: empresa[e.nombre] }))} boton="Guardar los datos" guardar={(valores) => cambiar('PUT', '', valores)} />
      {error && <p role="alert" className="error">{error}</p>}
      {pregunta && (
        <Formulario entradas={[]} boton="Sí, desactivar" guardar={() => activar(false)} cancelar={() => setPregunta(false)}>
          <p>Ya no se le abrirán meses nuevos. Lo ya hecho se conserva, y puedes activarla otra vez.</p>
        </Formulario>
      )}
      {!pregunta && (
        <div className="botones">
          {empresa.activa
            ? <button type="button" className="boton" onClick={() => setPregunta(true)}>Desactivar la empresa</button>
            : <button type="button" className="boton atento" disabled={ocupado} onClick={() => void hacer(() => activar(true))}>Volver a activar la empresa</button>}
        </div>
      )}
    </>
  );
}

/** Se sube al elegirlo. */
function PonerLogo({ subir }: { subir: (archivo: File) => Promise<void> }) {
  const { ocupado, error, hacer } = useAccion();
  const elegir = ({ currentTarget: campo }: ChangeEvent<HTMLInputElement>) => {
    const archivo = campo.files?.[0];
    // Vacío de nuevo, para poder elegir otra vez el mismo archivo si algo falló.
    if (archivo) void hacer(() => subir(archivo)).then(() => { campo.value = ''; });
  };
  return (
    <div className="formulario">
      <label htmlFor="archivo">Imagen del logo</label>
      <input id="archivo" type="file" accept="image/png,image/jpeg" disabled={ocupado} aria-describedby="archivo-ayuda" onChange={elegir} />
      <small id="archivo-ayuda">{ocupado ? 'Subiendo…' : 'PNG o JPG, de hasta 1 MB. Se sube al elegirlo; si ya hay uno, lo reemplaza.'}</small>
      {error && <p role="alert" className="error">{error}</p>}
    </div>
  );
}

import { type FormEvent, type ReactNode, useId, useState } from 'react';
import { useAccion } from './useDatos';

export interface Entrada<N extends string> {
  nombre: N; etiqueta: string; valor?: string | number | null; opcional?: boolean; ayuda?: string;
  tipo?: 'text' | 'email' | 'tel' | 'date'; opciones?: { valor: string | number; texto: string }[]; alElegir?: (valor: string) => void;
}
/** Lo escrito, sin espacios a los lados. Nulo si quedó vacío. */
export type Valores<N extends string> = Record<N, string | null>;

interface Datos<N extends string> {
  entradas: Entrada<N>[]; boton: string; guardar: (valores: Valores<N>) => Promise<void>;
  /** Si se abrió con un botón: cómo cerrarlo sin guardar. */
  cancelar?: () => void;
  /** Lo que va antes de los campos. */
  children?: ReactNode;
  /** Lo que va después, si no es un campo más. */
  pie?: ReactNode;
}

/** Un formulario de administración. Si la API rechaza el cambio, muestra el motivo y conserva lo escrito. */
export function Formulario<N extends string>({ entradas, boton, guardar, cancelar, children, pie }: Datos<N>) {
  const id = useId();
  const { ocupado, error, hacer } = useAccion();
  const [guardado, setGuardado] = useState(false);

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const escrito = new FormData(evento.currentTarget);
    const valores = Object.fromEntries(entradas.map(({ nombre }) => [nombre, String(escrito.get(nombre)).trim() || null])) as Valores<N>;
    setGuardado(await hacer(() => guardar(valores)));
  }

  return (
    <form className="formulario" onSubmit={(e) => void enviar(e)} onChange={() => setGuardado(false)}>
      {children}
      {entradas.map((entrada, i) => <Casilla key={entrada.nombre} id={`${id}${entrada.nombre}`} entrada={entrada} enfocar={i === 0 && cancelar !== undefined} />)}
      {pie}
      {error && <p role="alert" className="error">{error}</p>}
      <div className="botones">
        <button className={`boton ${cancelar ? 'claro' : 'principal'}`} disabled={ocupado}>{boton}</button>
        {cancelar && <button type="button" className="enlace" autoFocus={entradas.length === 0} onClick={cancelar}>Cancelar</button>}
        <span role="status" className="suave">{guardado && 'Guardado.'}</span>
      </div>
    </form>
  );
}

function Casilla<N extends string>({ id, entrada, enfocar }: { id: string; entrada: Entrada<N>; enfocar: boolean }) {
  const { nombre, etiqueta, valor, opcional, ayuda, tipo = 'text', opciones, alElegir } = entrada;
  const comunes = { id, name: nombre, required: !opcional, defaultValue: valor ?? '', autoFocus: enfocar, 'aria-describedby': ayuda && `${id}-ayuda` };
  return (
    <div className="casilla">
      <label htmlFor={id}>{etiqueta}{opcional && ' (opcional)'}</label>
      {opciones ? (
        <select {...comunes} onChange={(e) => alElegir?.(e.target.value)}>
          <option value="" disabled={!opcional}>{opcional ? 'Todavía no' : 'Elige'}</option>
          {opciones.map((o) => <option key={o.valor} value={o.valor}>{o.texto}</option>)}
        </select>
      ) : <input {...comunes} type={tipo} autoComplete="off" />}
      {ayuda && <small id={`${id}-ayuda`}>{ayuda}</small>}
    </div>
  );
}

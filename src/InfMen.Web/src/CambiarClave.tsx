import { type FormEvent, useState } from 'react';
import { Marco } from './Marco';
import { useSesion } from './sesion';
import { mensajeDe } from './useDatos';

export function CambiarClave() {
  const { api } = useSesion();
  const [error, setError] = useState('');
  const [lista, setLista] = useState(false);

  async function cambiar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const formulario = evento.currentTarget;
    const { actual, nueva, repetida } = Object.fromEntries(new FormData(formulario));
    setLista(false);
    if (nueva !== repetida) { setError('Las dos claves nuevas no son iguales.'); return; }
    try {
      await api.mandar('PUT', 'sesion/clave', { actual, nueva });
      formulario.reset();
      setError('');
      setLista(true);
    } catch (fallo) {
      setError(mensajeDe(fallo));
    }
  }

  return (
    <Marco izquierda={null}>
      <h1>Cambiar mi clave</h1>
      <form className="formulario" onSubmit={(e) => void cambiar(e)}>
        <label htmlFor="actual">Clave actual</label>
        <input id="actual" name="actual" type="password" autoComplete="current-password" required />
        <label htmlFor="nueva">Clave nueva</label>
        <input id="nueva" name="nueva" type="password" autoComplete="new-password" required />
        <label htmlFor="repetida">Repite la clave nueva</label>
        <input id="repetida" name="repetida" type="password" autoComplete="new-password" required />
        {error && <p role="alert" className="error">{error}</p>}
        {lista && <p role="status">Listo: tu clave cambió.</p>}
        <div className="botones"><button className="boton principal">Cambiar la clave</button><a className="boton" href="#/">Volver</a></div>
      </form>
    </Marco>
  );
}

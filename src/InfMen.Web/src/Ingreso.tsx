import { type FormEvent, useState } from 'react';
import { Anillo, type Tramo } from './Anillo';
import { crearApi } from './api';
import { mesPorReportar, moverMes, nombreDeMes } from './fechas';
import type { Sesion } from './tipos';
import { mensajeDe } from './useDatos';

const MESES_DEL_ANIO = 12;

/** Los doce meses hasta el que toca reportar, que es el encendido. */
const anio = (mes: string): Tramo[] =>
  Array.from({ length: MESES_DEL_ANIO }, (_, i) => ({
    id: i, tono: i === MESES_DEL_ANIO - 1 ? 'ambar' : 'hielo', parte: i === MESES_DEL_ANIO - 1 ? 1 : (i + 1) / MESES_DEL_ANIO,
    letras: nombreDeMes(moverMes(mes, i + 1 - MESES_DEL_ANIO)).slice(0, 3),
  }));

export function Ingreso({ motivo, alEntrar }: { motivo: string; alEntrar: (sesion: Sesion) => void }) {
  const [error, setError] = useState(motivo);
  const [ocupado, setOcupado] = useState(false);
  const mes = mesPorReportar();

  async function entrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const datos = Object.fromEntries(new FormData(evento.currentTarget));
    setOcupado(true);
    try {
      alEntrar(await crearApi().mandar<Sesion>('POST', 'sesion', datos));
    } catch (fallo) {
      setError(mensajeDe(fallo));
      setOcupado(false);
    }
  }

  return (
    <div className="pantalla ingreso">
      <div className="lado">
        <Anillo tramos={anio(mes)}><span className="mes-grande">{nombreDeMes(mes)}</span><span>es el mes por reportar</span></Anillo>
      </div>
      <main className="trabajo">
        <h1>InfMen</h1>
        <p className="entrada">El reporte mensual de salud ocupacional de cada empresa.</p>
        <form className="formulario" onSubmit={(e) => void entrar(e)}>
          <label htmlFor="correo">Correo</label>
          <input id="correo" name="correo" type="email" autoComplete="username" required autoFocus />
          <label htmlFor="clave">Clave</label>
          <input id="clave" name="clave" type="password" autoComplete="current-password" required />
          {error && <p role="alert" className="error">{error}</p>}
          <button className="boton principal" disabled={ocupado}>{ocupado ? 'Entrando…' : 'Entrar'}</button>
        </form>
      </main>
    </div>
  );
}

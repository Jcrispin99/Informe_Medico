import { createContext, useContext } from 'react';
import type { Api } from './api';
import type { Sesion, Usuario } from './tipos';

const LUGAR = 'infmen.sesion';

/** Se guarda solo mientras la pestaña está abierta: las computadoras se comparten. */
export function recordar(sesion: Sesion | null) {
  if (sesion) sessionStorage.setItem(LUGAR, JSON.stringify(sesion));
  else sessionStorage.removeItem(LUGAR);
}

export function sesionGuardada(ahora = new Date()): Sesion | null {
  const texto = sessionStorage.getItem(LUGAR);
  const sesion = texto ? (JSON.parse(texto) as Sesion) : null;
  return sesion && new Date(sesion.vence) > ahora ? sesion : null;
}

export interface Contexto { api: Api; usuario: Usuario; salir: (motivo?: string) => void }
export const ContextoDeSesion = createContext<Contexto | null>(null);

export function useSesion() {
  const contexto = useContext(ContextoDeSesion);
  if (!contexto) throw new Error('Falta la sesión.');
  return contexto;
}

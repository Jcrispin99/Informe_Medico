import { type DependencyList, useCallback, useEffect, useState } from 'react';
import { ErrorApi } from './api';

/** El mensaje para mostrar. Si no vino de la API es un error de programación y no se tapa. */
export function mensajeDe(error: unknown) {
  if (error instanceof ErrorApi) return error.message;
  throw error;
}

/** Pide datos al mostrarse y cuando cambia algo de la lista. Si llega tarde una respuesta vieja, no pisa a la nueva. */
export function useDatos<T>(pedir: () => Promise<T>, segun: DependencyList) {
  const [datos, setDatos] = useState<T | null>(null);
  const [error, setError] = useState('');
  const [vez, setVez] = useState(0);

  useEffect(() => {
    let vigente = true;
    pedir().then(
      (nuevos) => { if (vigente) { setDatos(nuevos); setError(''); } },
      (fallo: unknown) => { if (vigente) setError(mensajeDe(fallo)); },
    );
    return () => { vigente = false; };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [...segun, vez]);

  return { datos, error, poner: setDatos, recargar: useCallback(() => setVez((v) => v + 1), []) };
}

/** Un cambio que alguien pide con un botón: mientras dura está ocupado y, si falla, deja el motivo a la vista. */
export function useAccion() {
  const [ocupado, setOcupado] = useState(false);
  const [error, setError] = useState('');

  /** Verdadero si salió bien. */
  async function hacer(accion: () => Promise<void>) {
    setOcupado(true);
    try {
      await accion();
      setError('');
      return true;
    } catch (fallo) {
      setError(mensajeDe(fallo));
      return false;
    } finally {
      setOcupado(false);
    }
  }
  return { ocupado, error, hacer, olvidarError: () => setError('') };
}

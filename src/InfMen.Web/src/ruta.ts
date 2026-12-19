import { useSyncExternalStore } from 'react';

// Las direcciones van después de #, así el servidor siempre entrega la misma página.
const suscribir = (oyente: () => void) => {
  addEventListener('hashchange', oyente);
  return () => removeEventListener('hashchange', oyente);
};

/** «#/entrega/12» es ['entrega', '12']. */
export const useRuta = () => useSyncExternalStore(suscribir, () => location.hash).replace(/^#\/?/, '').split('/');

export const ir = (...partes: (string | number)[]) => { location.hash = '/' + partes.join('/'); };
/** Cambia la dirección sin dejar un paso atrás: para lo que se prende y se apaga dentro de una misma pantalla. */
export const ajustar = (...partes: (string | number)[]) => location.replace('#/' + partes.join('/'));

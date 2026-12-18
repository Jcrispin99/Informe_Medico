import type { Entrada } from './Formulario';
import type { Cuenta, Rol } from './tipos';

/** Lo que se pide de una cuenta. La colegiatura, solo a quien es médico. */
export const datosDeCuenta = (rol: Rol, cuenta?: Cuenta): Entrada<'nombre' | 'correo' | 'colegiatura'>[] => [
  { nombre: 'nombre', etiqueta: 'Nombre', valor: cuenta?.nombre ?? null },
  { nombre: 'correo', etiqueta: 'Correo', tipo: 'email', valor: cuenta?.correo ?? null, ayuda: 'Con él entra al sistema.' },
  ...(rol === 'Medico' ? [{ nombre: 'colegiatura' as const, etiqueta: 'Colegiatura', opcional: true, valor: cuenta?.colegiatura ?? null }] : []),
];

export const claveParaDar = (etiqueta: string): Entrada<'clave'> =>
  ({ nombre: 'clave', etiqueta, ayuda: 'Al menos 12 caracteres. Dásela en persona y pídele que la cambie al entrar.' });

/** La lista con alguien más, en orden alfabético. */
export const conOtro = <T extends { nombre: string }>(lista: T[], nuevo: T) => [...lista, nuevo].sort((a, b) => a.nombre.localeCompare(b.nombre, 'es'));

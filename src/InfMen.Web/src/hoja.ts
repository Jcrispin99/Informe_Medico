import type { Entrega, Indicador, Seccion, Valor, ValorNuevo } from './tipos';

/** Un campo tal como se ve en la pantalla. */
export interface Escrito { cantidad: string; detalle: string }
/** Lo que el médico cambió y todavía no está guardado, por código de indicador. */
export type Escritos = Readonly<Record<string, Escrito>>;

export interface Fila extends Escrito {
  codigo: string; nombre: string; queContar: string; llevaDetalle: boolean; mesAnterior: number | null;
  falta: 'cantidad' | 'formato' | 'detalle' | null;
}
export interface SeccionDeHoja { numero: number; nombre: string; filas: Fila[]; faltan: number }

export const nombresDe = (catalogo: Seccion[], codigos: string[]) =>
  catalogo.flatMap((s) => s.indicadores).filter((i) => codigos.includes(i.codigo)).map((i) => i.nombre);

const CANTIDAD_MAXIMA = 1_000_000;

export const esEntero = (texto: string) => /^\s*\d+\s*$/.test(texto) && Number(texto) <= CANTIDAD_MAXIMA;
const estaVacio = (texto: string) => texto.trim() === '';

function queFalta({ cantidad, detalle }: Escrito, llevaDetalle: boolean): Fila['falta'] {
  if (estaVacio(cantidad)) return 'cantidad';
  if (!esEntero(cantidad)) return 'formato';
  return llevaDetalle && estaVacio(detalle) ? 'detalle' : null;
}

export const enPantalla = (valor: Valor): Escrito => ({ cantidad: valor.cantidad?.toString() ?? '', detalle: valor.detalle ?? '' });

export function armarHoja(catalogo: Seccion[], entrega: Pick<Entrega, 'valores'>, escritos: Escritos): SeccionDeHoja[] {
  const valores = new Map(entrega.valores.map((v) => [v.codigo, v]));
  const fila = (indicador: Indicador, valor: Valor): Fila => {
    const { codigo, nombre, queContar, pideDetalle } = indicador;
    const escrito = escritos[codigo] ?? enPantalla(valor);
    const llevaDetalle = pideDetalle && esEntero(escrito.cantidad) && Number(escrito.cantidad) > 0;
    return { codigo, nombre, queContar, ...escrito, llevaDetalle, mesAnterior: valor.mesAnterior, falta: queFalta(escrito, llevaDetalle) };
  };
  return catalogo
    .map(({ numero, nombre, indicadores }) => {
      const filas = indicadores.flatMap((i) => { const valor = valores.get(i.codigo); return valor ? [fila(i, valor)] : []; });
      return { numero, nombre, filas, faltan: filas.filter((f) => f.falta).length };
    })
    .filter((s) => s.filas.length > 0);
}

export const llenos = (hoja: SeccionDeHoja[]) => hoja.reduce((suma, s) => suma + s.filas.length - s.faltan, 0);

/** Cuánto falta para enviar y en qué sección está. Nulo si ya se puede. */
export function loQueFalta(hoja: SeccionDeHoja[]) {
  const faltan = hoja.reduce((suma, s) => suma + s.faltan, 0);
  if (!faltan) return null;
  return { texto: faltan === 1 ? 'Falta 1 dato por llenar.' : `Faltan ${faltan} datos por llenar.`, seccion: hoja.findIndex((s) => s.faltan) };
}

/** Lo mal escrito se queda en la pantalla, a la vista, y no se guarda: corregirlo solo haría que «1.5» terminara en 15. */
export const listos = (escritos: Escritos): Escritos =>
  Object.fromEntries(Object.entries(escritos).filter(([, { cantidad }]) => estaVacio(cantidad) || esEntero(cantidad)));

export const paraGuardar = (escritos: Escritos): ValorNuevo[] =>
  Object.entries(escritos).map(([codigo, { cantidad, detalle }]) => ({
    codigo, cantidad: estaVacio(cantidad) ? null : Number(cantidad), detalle: (Number(cantidad) > 0 && detalle.trim()) || null,
  }));

/** Quita lo que ya se guardó, salvo lo que se volvió a cambiar mientras tanto. */
export const trasGuardar = (escritos: Escritos, enviados: Escritos): Escritos =>
  Object.fromEntries(Object.entries(escritos).filter(([codigo, escrito]) => enviados[codigo] !== escrito));

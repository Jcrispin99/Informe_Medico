/** Lo que nadie llenó no es un cero. */
export const numero = (valor: number | null | undefined) => valor?.toLocaleString('es-PE') ?? '—';

/** La suma de lo que hay. Nula solo si no hay nada. */
export const sumar = (valores: (number | null)[]) => valores.reduce((suma, valor) => (valor === null ? suma : (suma ?? 0) + valor), null);

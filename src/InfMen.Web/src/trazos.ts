// El anillo se dibuja en una caja de 480, con el primer tramo arriba.

const CENTRO = 240;
const RADIO = 196;
const HUECO = 3;
/** Qué parte de un tramo puede ser hueco, para que con muchos no desaparezcan. */
const HUECO_MAXIMO = 0.25;

const punto = (grados: number) => {
  const angulo = ((grados - 90) * Math.PI) / 180;
  return { x: CENTRO + RADIO * Math.cos(angulo), y: CENTRO + RADIO * Math.sin(angulo) };
};
const escribir = ({ x, y }: { x: number; y: number }) => `${x.toFixed(1)} ${y.toFixed(1)}`;

/** El trazo del tramo `i` de `n`. `parte` va de 0 a 1 y dice cuánto está lleno. */
export function tramo(i: number, n: number, parte = 1) {
  if (parte <= 0) return '';
  const paso = 360 / n;
  const hueco = Math.min(HUECO, paso * HUECO_MAXIMO);
  const desde = i * paso + hueco / 2;
  const ancho = (paso - hueco) * parte;
  return `M${escribir(punto(desde))}A${RADIO} ${RADIO} 0 ${ancho > 180 ? 1 : 0} 1 ${escribir(punto(desde + ancho))}`;
}

/** La esquina de un dibujo de ese lado, para que quede al centro de su tramo. */
export function centro(i: number, n: number, lado: number) {
  const { x, y } = punto(((i + 0.5) * 360) / n);
  return { x: x - lado / 2, y: y - lado / 2 };
}

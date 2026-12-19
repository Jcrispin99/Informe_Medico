// El anillo se dibuja en una caja de 480, con el primer tramo arriba.

const CENTRO = 240;
const RADIO = 196;
const HUECO = 3;
/** Qué parte de un tramo puede ser hueco, para que con muchos no desaparezcan. */
const HUECO_MAXIMO = 0.25;

/** Un trozo de la vuelta, en grados y con su hueco incluido. */
export interface Arco { desde: number; ancho: number }

/** Reparte la vuelta según lo que pesa cada uno. Si nada pesa, nadie ocupa sitio. */
export function repartir(pesos: number[]): Arco[] {
  const total = pesos.reduce((suma, peso) => suma + peso, 0);
  let desde = 0;
  return pesos.map((peso) => {
    const arco = { desde, ancho: total && (360 * peso) / total };
    desde += arco.ancho;
    return arco;
  });
}

const punto = (grados: number) => {
  const angulo = ((grados - 90) * Math.PI) / 180;
  return { x: CENTRO + RADIO * Math.cos(angulo), y: CENTRO + RADIO * Math.sin(angulo) };
};
const escribir = ({ x, y }: { x: number; y: number }) => `${x.toFixed(1)} ${y.toFixed(1)}`;

/** El trazo de un arco. `parte` va de 0 a 1 y dice cuánto está lleno. */
export function tramo(arco: Arco, parte = 1) {
  const hueco = Math.min(HUECO, arco.ancho * HUECO_MAXIMO);
  const desde = arco.desde + hueco / 2;
  const ancho = (arco.ancho - hueco) * parte;
  if (ancho <= 0) return '';
  return `M${escribir(punto(desde))}A${RADIO} ${RADIO} 0 ${ancho > 180 ? 1 : 0} 1 ${escribir(punto(desde + ancho))}`;
}

/** La esquina de un dibujo de ese lado, para que quede al centro de su tramo. */
export function centro({ desde, ancho }: Arco, lado: number) {
  const { x, y } = punto(desde + ancho / 2);
  return { x: x - lado / 2, y: y - lado / 2 };
}

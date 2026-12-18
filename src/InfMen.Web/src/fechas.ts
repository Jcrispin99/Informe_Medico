// Los meses viajan como «2026-11» y los días como «2026-12-05». La hora que vale es la de Perú, que no cambia en el año.

const MESES = ['enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto', 'setiembre', 'octubre', 'noviembre', 'diciembre'];
const HORAS_DE_PERU = -5;

const partes = (texto: string) => texto.split('-').map(Number) as [anio: number, mes: number, dia?: number];
const enPeru = (instante: Date) => new Date(instante.getTime() + HORAS_DE_PERU * 3_600_000).toISOString();

export const nombreDeMes = (mes: string) => MESES[partes(mes)[1] - 1] ?? mes;
export const mesLargo = (mes: string) => `${nombreDeMes(mes)} de ${partes(mes)[0]}`;
export const dia = (fecha: string) => `${partes(fecha)[2]} de ${nombreDeMes(fecha)}`;

export const fechaLarga = (fecha: string) => `${dia(fecha)} de ${partes(fecha)[0]}`;
export function rango(desde: string | null, hasta: string | null) {
  if (desde && hasta) return `Del ${fechaLarga(desde)} al ${fechaLarga(hasta)}`;
  if (desde) return `Desde el ${fechaLarga(desde)}`;
  return hasta ? `Hasta el ${fechaLarga(hasta)}` : 'Sin límite de fechas';
}

export function moverMes(mes: string, cuanto: number) {
  const [anio, numero] = partes(mes);
  return new Date(Date.UTC(anio, numero - 1 + cuanto, 1)).toISOString().slice(0, 7);
}

export function momento(instante: string) {
  const local = enPeru(new Date(instante));
  return `${dia(local.slice(0, 10))}, ${local.slice(11, 16)}`;
}

export const hora = (instante: Date) => enPeru(instante).slice(11, 16);

/** El mes en curso: ya se puede ir llenando. */
export const mesActual = (ahora = new Date()) => enPeru(ahora).slice(0, 7);
/** El último mes que ya terminó. */
export const mesPorReportar = (ahora = new Date()) => moverMes(mesActual(ahora), -1);

const hoy = (ahora: Date) => enPeru(ahora).slice(0, 10);
export const vencio = (limite: string, ahora = new Date()) => hoy(ahora) > limite;
/** Los dos extremos cuentan. Sin fecha de inicio, vale desde siempre; sin fecha de fin, sigue vigente. */
export const vigente = (desde: string | null, hasta: string | null, ahora = new Date()) => (desde === null || desde <= hoy(ahora)) && (hasta === null || !vencio(hasta, ahora));

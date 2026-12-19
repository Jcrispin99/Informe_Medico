import { vi } from 'vitest';
import type { Avance, Cifras, Cuenta, Empresa, EmpresaResumen, Entrega, EntregaResumen, ExamenesDelMes, Indicador, Reporte, ReporteDeEmpresa, Rol, Seccion, Sesion, Tablero } from '../src/tipos';

/** Lo que responde la API a «MÉTODO ruta»: los datos, o una función que los calcula. */
type Rutas = Record<string, unknown>;

export class Rechazo { constructor(readonly estado: number, readonly title: string) {} }

/** Una API de mentira. Devuelve la lista de lo que se le pidió cambiar. */
export function servidor(rutas: Rutas) {
  const pedidos: [ruta: string, datos: unknown][] = [];
  vi.spyOn(globalThis, 'fetch').mockImplementation(async (url, opciones) => {
    const ruta = `${opciones?.method} ${String(url).replace('/api/', '')}`;
    const cuerpo = opciones?.body;
    const datos = cuerpo instanceof FormData ? Object.fromEntries(cuerpo) : cuerpo ? (JSON.parse(String(cuerpo)) as unknown) : undefined;
    if (opciones?.method !== 'GET') pedidos.push([ruta, datos]);
    const respuesta = rutas[ruta] instanceof Function ? await (rutas[ruta] as (d: unknown) => unknown)(datos) : rutas[ruta];
    if (respuesta === undefined) return new Response('{}', { status: 404 });
    if (respuesta instanceof Rechazo) return new Response(JSON.stringify({ title: respuesta.title }), { status: respuesta.estado });
    return respuesta === null ? new Response(null, { status: 204 }) : new Response(JSON.stringify(respuesta));
  });
  return pedidos;
}

/** Deja quieta la fecha, pero no los relojes: las pantallas siguen respondiendo. */
export const estando = (instante: string) => vi.useFakeTimers({ toFake: ['Date'], now: new Date(instante) });

export const sesion = (rol: Rol, vence = '2099-01-01T00:00:00Z'): Sesion => ({ token: 't', vence, usuario: { nombre: 'Ana Ruiz', correo: 'ana@infmen.test', rol } });
export const entrarComo = (rol: Rol) => sessionStorage.setItem('infmen.sesion', JSON.stringify(sesion(rol)));

const indicador = (codigo: string, nombre: string, llena: Indicador['llena'] = 'CadaMedico', pideDetalle = false): Indicador =>
  ({ codigo, nombre, unidad: 'casos', llena, pideDetalle, queContar: `Qué contar en ${codigo}` });
export const CATALOGO: Seccion[] = [
  { numero: 0, nombre: 'Datos generales', indicadores: [indicador('0.2', 'Total de trabajadores', 'Titular')] },
  { numero: 1, nombre: 'Exámenes médicos', indicadores: [indicador('1.3.1', 'Cesados'), indicador('1.3.2', 'Programados')] },
  { numero: 5, nombre: 'Capacitaciones', indicadores: [indicador('5.10', 'Otros temas', 'CadaMedico', true)] },
];

export const resumen = (cambios: Partial<EntregaResumen> = {}): EntregaResumen => ({
  id: 7, reporteId: 3, empresa: { id: 1, razonSocial: 'Minera Ejemplo S.A.C.' }, ordenNumero: 'OS-15', mes: '2026-11', limite: '2099-12-05', estado: 'Borrador', esTitular: true, llenos: 2, total: 4, observacion: null, ...cambios,
});
export const entrega = (cambios: Partial<Entrega> = {}): Entrega => ({
  ...resumen(), medico: 'Ana Ruiz',
  valores: [['0.2', 208], ['1.3.1', 3], ['1.3.2', null], ['5.10', null]].map(([codigo, cantidad]) => ({ codigo, cantidad, detalle: null, mesAnterior: 4 })) as Entrega['valores'], ...cambios,
});

export const avance = (cambios: Partial<Avance> = {}): Avance => ({
  id: 7, medico: { id: 20, nombre: 'Ana Ruiz', activo: true }, esTitular: true, estado: 'Enviada', llenos: 4, total: 4, enviadaEl: '2026-12-03T19:10:00Z', observacion: null, ...cambios,
});
export const LUIS = avance({ id: 8, medico: { id: 21, nombre: 'Luis Soto', activo: true }, esTitular: false, llenos: 2, total: 3 });

export const reporte = (cambios: Partial<Reporte> = {}): Reporte => ({
  id: 3, empresa: { id: 1, razonSocial: 'Minera Ejemplo S.A.C.' }, mes: '2026-11', limite: '2026-12-05', ordenNumero: 'OS-15', estado: 'EnRevision', cerradoPor: null, cerradoEl: null,
  entregas: [avance(), LUIS], calculados: [{ nombre: 'Cumplimiento de retiro', unidad: '%', valor: 66.7 }, { nombre: 'Total de días', unidad: 'días', valor: null }],
  indicadores: [
    { codigo: '0.2', total: 1208, partes: [{ medicoId: 20, medico: 'Ana Ruiz', cantidad: 1208, detalle: null }] },
    { codigo: '1.3.1', total: 25, partes: [{ medicoId: 20, medico: 'Ana Ruiz', cantidad: 10, detalle: null }, { medicoId: 21, medico: 'Luis Soto', cantidad: 15, detalle: null }] },
    { codigo: '1.3.2', total: null, partes: [] },
    { codigo: '5.10', total: 1, partes: [{ medicoId: 21, medico: 'Luis Soto', cantidad: 1, detalle: 'Señalización' }] },
  ], ...cambios,
});

export const cifras = (cambios: Partial<Cifras> = {}): Cifras => ({ trabajadores: 1258, examenes: 40, diasDeDescanso: 19, retirosProgramados: 4, retirosHechos: 3, ...cambios });

export const tablero = (cambios: Partial<Tablero> = {}): Tablero => ({
  mes: '2026-11', limite: '2026-12-05', sinReporte: [], cifras: cifras(), anterior: cifras({ trabajadores: 1200, diasDeDescanso: null, retirosHechos: 2 }), reportes: [
    { id: 3, empresa: { id: 1, razonSocial: 'Minera Ejemplo S.A.C.' }, ordenNumero: 'OS-15', estado: 'EnRevision', examenes: 25, entregas: [avance(), LUIS] },
    { id: 4, empresa: { id: 2, razonSocial: 'Pesquera Bahía Azul' }, ordenNumero: 'OS-20', estado: 'Abierto', examenes: null, entregas: [avance({ estado: 'Borrador' }), avance({ id: 9, estado: 'Devuelta' })] },
    { id: 5, empresa: { id: 3, razonSocial: 'Textiles del Centro' }, ordenNumero: 'OS-30', estado: 'Cerrado', examenes: 15, entregas: [avance()] },
  ], ...cambios,
});

/** Los últimos seis meses, de junio a noviembre. Sin elegir órdenes, los elegidos son todos. */
export const meses = (totales: (number | null)[], elegidos = totales): ExamenesDelMes[] =>
  totales.map((total, i) => ({ mes: `2026-${String(i + 6).padStart(2, '0')}`, total, elegidos: elegidos[i] ?? null }));

/** Una empresa con tres órdenes a la vez. Sin elegir, se suman todas. */
export const suma = (cambios: Partial<ReporteDeEmpresa> = {}): ReporteDeEmpresa => ({
  empresa: { id: 1, razonSocial: 'Minera Ejemplo S.A.C.' }, mes: '2026-11', sinReporte: [],
  ordenes: [
    { id: 60, reporteId: 3, numero: 'OS-15', estado: 'Cerrado', elegida: true, alCierre: true, examenes: 25 },
    { id: 61, reporteId: 6, numero: 'OS-16', estado: 'Abierto', elegida: true, alCierre: true, examenes: 10 },
    { id: 62, reporteId: 7, numero: 'OS-17', estado: 'EnRevision', elegida: true, alCierre: true, examenes: 5 },
  ],
  cifras: cifras(), anterior: cifras({ trabajadores: 1200, diasDeDescanso: null, retirosHechos: 2 }), meses: meses([null, 20, 22, 21, 30, 40]),
  resultados: [{ nombre: 'Preocupacionales', aptos: 20, conRestriccion: 3, noAptos: 1 }, { nombre: 'Anuales', aptos: null, conRestriccion: null, noAptos: null }],
  cronicas: [{ nombre: 'sobrepeso', unidad: '%', valor: 20 }, { nombre: 'obesidad', unidad: '%', valor: 4.5 }, { nombre: 'dislipidemia', unidad: '%', valor: 25 }, { nombre: 'diabetes', unidad: '%', valor: null }],
  indicadores: [
    { codigo: '0.2', total: 1258, partes: [{ reporteId: 3, cantidad: 1208 }, { reporteId: 6, cantidad: 50 }] },
    { codigo: '1.3.1', total: 25, partes: [{ reporteId: 3, cantidad: 25 }] },
    { codigo: '1.3.2', total: null, partes: [] },
    { codigo: '5.10', total: 2, partes: [{ reporteId: 6, cantidad: 1 }, { reporteId: 7, cantidad: 1 }] },
  ], ...cambios,
});

const ANA = { id: 20, nombre: 'Ana Ruiz', activo: true };
export const enLista = (cambios: Partial<EmpresaResumen> = {}): EmpresaResumen => ({
  id: 1, ruc: '20123456786', razonSocial: 'Minera Ejemplo S.A.C.', nombreComercial: null, activa: true, tieneLogo: false, ordenesVigentes: [{ numero: 'OS-15', titular: 'Ana Ruiz' }], ...cambios,
});
export const empresa = (cambios: Partial<Empresa> = {}): Empresa => ({
  id: 1, ruc: '20123456786', razonSocial: 'Minera Ejemplo S.A.C.', nombreComercial: null, direccion: 'Av. Uno 123', correo: null, telefono: null, contacto: null, activa: true, tieneLogo: false,
  medicos: [{ id: 50, medico: ANA, desde: '2026-01-01', hasta: null, ordenes: [] }],
  ordenes: [{ id: 60, numero: 'OS-15', fechaContratacion: '2026-01-01', fechaFin: null, titular: ANA }], ...cambios,
});
export const cuenta = (cambios: Partial<Cuenta> = {}): Cuenta => ({ ...ANA, correo: 'ana@infmen.test', rol: 'Medico', colegiatura: 'CMP-1', ...cambios });

// Los datos tal como los da la API. Ver README.md, sección API.

export type Rol = 'Medico' | 'Supervisor' | 'Administrador';
export type EstadoEntrega = 'Borrador' | 'Enviada' | 'Devuelta' | 'Retirada';
export type EstadoReporte = 'Abierto' | 'EnRevision' | 'Cerrado';

export interface Usuario { nombre: string; correo: string; rol: Rol }
export interface Sesion { token: string; vence: string; usuario: Usuario }

export interface Indicador { codigo: string; nombre: string; unidad: string; llena: 'CadaMedico' | 'Titular'; pideDetalle: boolean; queContar: string }
export interface Seccion { numero: number; nombre: string; indicadores: Indicador[] }

export interface Medico { id: number; nombre: string; activo: boolean }
export interface EmpresaResumen {
  id: number; ruc: string; razonSocial: string; nombreComercial: string | null; activa: boolean; tieneLogo: boolean; ordenesVigentes: { numero: string; titular: string | null }[];
}
export interface Orden { id: number; numero: string; fechaContratacion: string; fechaFin: string | null; titular: Medico | null }
/** Sin órdenes, las atiende todas. */
export interface Asignacion { id: number; medico: Medico; desde: string | null; hasta: string | null; ordenes: number[] }
export interface Empresa {
  id: number; ruc: string; razonSocial: string; nombreComercial: string | null; direccion: string | null; correo: string | null; telefono: string | null; contacto: string | null;
  activa: boolean; tieneLogo: boolean; ordenes: Orden[]; medicos: Asignacion[];
}
export interface Cuenta { id: number; nombre: string; correo: string; rol: Rol; colegiatura: string | null; activo: boolean }

export interface EmpresaBreve { id: number; razonSocial: string }

export interface EntregaResumen {
  id: number; reporteId: number; empresa: EmpresaBreve; ordenNumero: string; mes: string; limite: string; estado: EstadoEntrega;
  esTitular: boolean; llenos: number; total: number; observacion: string | null;
}
/** Sin cantidad, el campo está vacío. */
export interface Valor { codigo: string; cantidad: number | null; detalle: string | null; mesAnterior: number | null }
export interface Entrega extends EntregaResumen { medico: string; valores: Valor[] }
export interface ValorNuevo { codigo: string; cantidad: number | null; detalle: string | null }

export interface Avance {
  id: number; medico: Medico; esTitular: boolean; estado: EstadoEntrega;
  llenos: number; total: number; enviadaEl: string | null; observacion: string | null;
}
export interface ReporteResumen { id: number; empresa: EmpresaBreve; ordenNumero: string; estado: EstadoReporte; examenes: number | null; entregas: Avance[] }
export type QueFalta = 'Orden' | 'Titular' | 'Abrir';
/** Una orden sin reporte o, sin número, una empresa que no tiene orden ese mes. */
export interface EmpresaSinReporte { id: number; razonSocial: string; ordenNumero: string | null; falta: QueFalta; motivo: string }
/** Un mes de un vistazo. Sin valor, nadie lo llenó. */
export interface Cifras { trabajadores: number | null; examenes: number | null; diasDeDescanso: number | null; retirosProgramados: number | null; retirosHechos: number | null }
export interface Tablero { mes: string; limite: string; reportes: ReporteResumen[]; sinReporte: EmpresaSinReporte[]; cifras: Cifras; anterior: Cifras }
/** Todos, y los de las órdenes elegidas. */
export interface ExamenesDelMes { mes: string; total: number | null; elegidos: number | null }

export interface Parte { medicoId: number; medico: string; cantidad: number; detalle: string | null }
export interface Linea { codigo: string; total: number | null; partes: Parte[] }
export interface Calculado { nombre: string; unidad: string; valor: number | null }
export interface Reporte {
  id: number; empresa: EmpresaBreve; mes: string; limite: string; ordenNumero: string; estado: EstadoReporte;
  cerradoPor: string | null; cerradoEl: string | null; entregas: Avance[]; indicadores: Linea[]; calculados: Calculado[];
}
/** Sin llegar al cierre, lo que se cuenta a fin de mes no se le suma. */
export interface OrdenDelMes { id: number; reporteId: number; numero: string; estado: EstadoReporte; elegida: boolean; alCierre: boolean; examenes: number | null }
export interface LineaDeEmpresa { codigo: string; total: number | null; partes: { reporteId: number; cantidad: number }[] }
export interface Resultado { nombre: string; aptos: number | null; conRestriccion: number | null; noAptos: number | null }
/** Todo es de las órdenes elegidas, menos la lista de órdenes y lo que falta. */
export interface ReporteDeEmpresa {
  empresa: EmpresaBreve; mes: string; ordenes: OrdenDelMes[]; sinReporte: EmpresaSinReporte[];
  cifras: Cifras; anterior: Cifras; meses: ExamenesDelMes[]; resultados: Resultado[]; cronicas: Calculado[]; indicadores: LineaDeEmpresa[];
}
export type Accion = 'Abierto' | 'ValorCambiado' | 'Enviada' | 'Devuelta' | 'Retirada' | 'TitularCambiado' | 'Cerrado' | 'Reabierto';
export interface Movimiento { cuando: string; quien: string; accion: Accion; medico: string | null; codigo: string | null; antes: string | null; despues: string | null; motivo: string | null }

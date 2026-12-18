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
  id: number; ruc: string; razonSocial: string; nombreComercial: string | null; activa: boolean; tieneLogo: boolean; ordenVigente: { numero: string; titular: string } | null;
}
export interface Orden { id: number; numero: string; fechaContratacion: string; fechaFin: string | null; titular: Medico }
export interface Asignacion { id: number; medico: Medico; desde: string; hasta: string | null }
export interface Empresa {
  id: number; ruc: string; razonSocial: string; nombreComercial: string | null; direccion: string | null; correo: string | null; telefono: string | null; contacto: string | null;
  activa: boolean; tieneLogo: boolean; ordenes: Orden[]; medicos: Asignacion[];
}
export interface Cuenta { id: number; nombre: string; correo: string; rol: Rol; colegiatura: string | null; activo: boolean }

export interface EmpresaBreve { id: number; razonSocial: string }

export interface EntregaResumen {
  id: number; reporteId: number; empresa: EmpresaBreve; mes: string; limite: string; estado: EstadoEntrega;
  esTitular: boolean; llenos: number; total: number; observacion: string | null;
}
/** Sin cantidad, el campo está vacío. */
export interface Valor { codigo: string; cantidad: number | null; detalle: string | null; mesAnterior: number | null }
export interface AvisoDeEntrega { regla: string; mensaje: string; codigos: string[]; explicacion: string | null }
export interface Entrega extends EntregaResumen { medico: string; valores: Valor[]; avisos: AvisoDeEntrega[] }
export interface ValorNuevo { codigo: string; cantidad: number | null; detalle: string | null }

export interface Avance {
  id: number; medico: Medico; esTitular: boolean; estado: EstadoEntrega;
  llenos: number; total: number; enviadaEl: string | null; observacion: string | null;
}
export interface ReporteResumen { id: number; empresa: EmpresaBreve; estado: EstadoReporte; entregas: Avance[] }
export interface EmpresaSinReporte { id: number; razonSocial: string; tieneOrden: boolean; motivo: string }
export interface Tablero { mes: string; limite: string; reportes: ReporteResumen[]; sinReporte: EmpresaSinReporte[] }
export interface ExamenesDelMes { mes: string; total: number | null }

export interface Parte { medicoId: number; medico: string; cantidad: number; detalle: string | null }
export interface Linea { codigo: string; total: number | null; partes: Parte[] }
export interface Calculado { nombre: string; unidad: string; valor: number | null }
export interface AvisoDeReporte { regla: string; mensaje: string; codigos: string[]; explicaciones: { medico: string; texto: string }[] }
export interface Reporte {
  id: number; empresa: EmpresaBreve; mes: string; limite: string; ordenNumero: string; estado: EstadoReporte;
  cerradoPor: string | null; cerradoEl: string | null; entregas: Avance[]; indicadores: Linea[]; calculados: Calculado[]; avisos: AvisoDeReporte[];
}
export type Accion = 'Abierto' | 'ValorCambiado' | 'Enviada' | 'Devuelta' | 'Retirada' | 'TitularCambiado' | 'Cerrado' | 'Reabierto';
export interface Movimiento { cuando: string; quien: string; accion: Accion; medico: string | null; codigo: string | null; antes: string | null; despues: string | null; motivo: string | null }

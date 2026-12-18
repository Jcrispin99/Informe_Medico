import { type Api, ErrorApi } from './api';
import { type Escrito, type Escritos, type Explicaciones, explicacionDe, listos, paraGuardar, trasGuardar } from './hoja';
import type { Entrega } from './tipos';

export interface Pagina {
  entrega: Entrega; escritos: Escritos; explicaciones: Explicaciones;
  ocupado: boolean; guardadoEl: Date | null; error: string | null;
}

/** Se espera a que termine de escribir: cada guardado de una entrega devuelta queda en el historial. */
const ESPERA = 1500;
const REINTENTO = 10_000;
const PASAJEROS = (estado: number) => estado === 0 || estado === 409 || estado >= 500;

/** La entrega abierta en pantalla. Guarda sola lo que cambia, un pedido a la vez, sin perder lo que se escribe mientras tanto. */
export class Cuaderno {
  private pagina: Pagina;
  private readonly oyentes = new Set<() => void>();
  private reloj: ReturnType<typeof setTimeout> | undefined;
  private enCurso: Promise<boolean> | null = null;

  constructor(private readonly api: Api, entrega: Entrega) {
    this.pagina = { entrega, escritos: {}, explicaciones: {}, ocupado: false, guardadoEl: null, error: null };
  }

  leer = () => this.pagina;

  suscribir = (oyente: () => void) => {
    this.oyentes.add(oyente);
    return () => { this.oyentes.delete(oyente); };
  };

  get pendiente() { return Object.keys(this.pagina.escritos).length > 0; }

  escribir(codigo: string, escrito: Escrito) {
    this.poner({ escritos: { ...this.pagina.escritos, [codigo]: escrito } });
    this.programar(ESPERA);
  }

  explicar(regla: string, texto: string) {
    this.poner({ explicaciones: { ...this.pagina.explicaciones, [regla]: texto } });
  }

  /** Falso si algo no se pudo guardar. */
  guardar = (): Promise<boolean> => {
    clearTimeout(this.reloj);
    this.enCurso ??= this.vaciar().finally(() => { this.enCurso = null; });
    return this.enCurso;
  };

  sinActividad = (seccion: number) => this.pedir('sin-actividad', () => ({ seccion }));

  enviar = () => this.pedir('enviar', () => {
    const { entrega, explicaciones } = this.pagina;
    return { explicaciones: Object.fromEntries(entrega.avisos.map((a) => [a.regla, explicacionDe(a, explicaciones)])) };
  });

  private async vaciar() {
    for (let enviados = listos(this.pagina.escritos); Object.keys(enviados).length > 0; enviados = listos(this.pagina.escritos)) {
      const mandados = enviados;
      const guardado = await this.intentar(async () => {
        const entrega = await this.api.mandar<Entrega>('PUT', this.ruta('valores'), { valores: paraGuardar(mandados) });
        this.poner({ entrega, escritos: trasGuardar(this.pagina.escritos, mandados), guardadoEl: new Date(), error: null });
      });
      if (!guardado) return false;
    }
    return true;
  }

  /** Primero guarda lo pendiente, para que la API trabaje sobre lo que se ve. */
  private async pedir(accion: string, datos: () => unknown) {
    if (this.pagina.ocupado) return;
    this.poner({ ocupado: true });
    if (await this.guardar()) {
      await this.intentar(async () => {
        this.poner({ entrega: await this.api.mandar<Entrega>('POST', this.ruta(accion), datos()), guardadoEl: new Date(), error: null });
      });
    }
    this.poner({ ocupado: false });
  }

  private async intentar(accion: () => Promise<void>) {
    try {
      await accion();
      return true;
    } catch (error) {
      if (!(error instanceof ErrorApi)) throw error;
      this.poner({ error: error.message });
      if (PASAJEROS(error.estado) && this.pendiente) this.programar(REINTENTO);
      return false;
    }
  }

  private ruta(accion: string) { return `entregas/${this.pagina.entrega.id}/${accion}`; }

  private programar(espera: number) {
    clearTimeout(this.reloj);
    this.reloj = setTimeout(this.guardar, espera);
  }

  private poner(cambio: Partial<Pagina>) {
    this.pagina = { ...this.pagina, ...cambio };
    this.oyentes.forEach((avisar) => avisar());
  }
}

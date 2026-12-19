/** Un pedido que no salió bien. El mensaje se puede mostrar tal cual; con estado 0, no hubo respuesta. */
export class ErrorApi extends Error {
  constructor(readonly estado: number, mensaje: string) { super(mensaje); }
}

export type Metodo = 'POST' | 'PUT' | 'DELETE';
export interface Api {
  leer<T>(ruta: string): Promise<T>;
  mandar<T>(metodo: Metodo, ruta: string, datos?: unknown): Promise<T>;
  subir(ruta: string, archivo: File): Promise<void>;
  /** Nulo si no existe. */
  imagen(ruta: string): Promise<Blob | null>;
}

const FALLO = 'Algo falló en el sistema. Inténtalo de nuevo.';
/** En estos, la API explica el motivo en `title`. */
const CON_MOTIVO = [400, 401, 409];
const MENSAJES: Record<number, string> = {
  403: 'No tienes permiso para hacer esto.',
  404: 'No se encontró. Puede que ya no tengas acceso.',
  // No lo responde la API sino nginx, que limita los intentos de entrar. Ver herramientas/preparar-vps.sh.
  429: 'Demasiados intentos. Espera un minuto y vuelve a probar.',
};

async function motivo(respuesta: Response) {
  if (!CON_MOTIVO.includes(respuesta.status)) return MENSAJES[respuesta.status] ?? FALLO;
  const cuerpo = (await respuesta.json().catch(() => null)) as { title?: string } | null;
  return cuerpo?.title ?? FALLO;
}

export function crearApi(token?: string, alVencer?: () => void): Api {
  const sesion: Record<string, string> = token ? { Authorization: `Bearer ${token}` } : {};

  async function pedir(ruta: string, opciones: RequestInit) {
    const respuesta = await fetch(`${import.meta.env.BASE_URL}api/${ruta}`, opciones).catch(() => { throw new ErrorApi(0, 'No hay conexión con el sistema.'); });
    if (respuesta.ok) return respuesta;
    if (respuesta.status === 401 && token) {
      alVencer?.();
      throw new ErrorApi(401, 'Tu sesión terminó. Vuelve a entrar.');
    }
    throw new ErrorApi(respuesta.status, await motivo(respuesta));
  }

  const json = async <T>(respuesta: Response) => (respuesta.status === 204 ? undefined : await respuesta.json()) as T;

  return {
    leer: async (ruta) => json(await pedir(ruta, { method: 'GET', headers: sesion })),
    mandar: async (metodo, ruta, datos) =>
      json(await pedir(ruta, { method: metodo, body: JSON.stringify(datos ?? {}), headers: { ...sesion, 'Content-Type': 'application/json' } })),
    subir: async (ruta, archivo) => {
      const cuerpo = new FormData();
      cuerpo.append('archivo', archivo);
      await pedir(ruta, { method: 'PUT', body: cuerpo, headers: sesion });
    },
    imagen: (ruta) =>
      pedir(ruta, { method: 'GET', headers: sesion }).then((r) => r.blob(), (error: unknown) => {
        if (error instanceof ErrorApi && error.estado === 404) return null;
        throw error;
      }),
  };
}

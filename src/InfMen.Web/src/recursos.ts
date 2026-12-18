import type { Api } from './api';
import type { Seccion } from './tipos';

/** Lo que no cambia durante la sesión se pide una sola vez. Si falla, se vuelve a pedir la próxima vez. */
function unaVez<T>(pedir: (api: Api, llave: string) => Promise<T>) {
  const porSesion = new WeakMap<Api, Map<string, Promise<T>>>();
  const leer = (api: Api, llave = '') => {
    const guardados = porSesion.get(api) ?? new Map<string, Promise<T>>();
    porSesion.set(api, guardados);
    const pedido = guardados.get(llave) ?? pedir(api, llave);
    guardados.set(llave, pedido);
    pedido.catch(() => guardados.delete(llave));
    return pedido;
  };
  return Object.assign(leer, { olvidar: (api: Api, llave: string) => { porSesion.get(api)?.delete(llave); } });
}

export const leerCatalogo = unaVez((api) => api.leer<Seccion[]>('catalogo'));

/** La dirección de la imagen para esta página, o nulo si la empresa no tiene logo. */
export const leerLogo = unaVez(async (api, empresa) => {
  const imagen = await api.imagen(`empresas/${empresa}/logo`);
  return imagen && URL.createObjectURL(imagen);
});

export async function subirLogo(api: Api, empresa: string, archivo: File) {
  await api.subir(`empresas/${empresa}/logo`, archivo);
  leerLogo.olvidar(api, empresa);
}

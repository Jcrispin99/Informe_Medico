import { useEffect, useState } from 'react';
import { leerLogo } from './recursos';
import { useSesion } from './sesion';
import type { EmpresaBreve } from './tipos';

/** El logo es un adorno: si no hay o no llega, no se muestra nada. */
export function Logo({ empresa }: { empresa: EmpresaBreve }) {
  const { api } = useSesion();
  const [direccion, setDireccion] = useState<string | null>(null);
  useEffect(() => {
    let vigente = true;
    leerLogo(api, String(empresa.id)).then((d) => { if (vigente) setDireccion(d); }, () => {});
    return () => { vigente = false; };
  }, [api, empresa.id]);
  return direccion && <img className="logo" src={direccion} alt={`Logo de ${empresa.razonSocial}`} />;
}

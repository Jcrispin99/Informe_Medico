import { useCallback, useMemo, useState } from 'react';
import { crearApi } from './api';
import { EmpresaNueva, Empresas } from './Empresas';
import { FichaEmpresa } from './FichaEmpresa';
import { CambiarClave } from './CambiarClave';
import { Ingreso } from './Ingreso';
import { Llenar } from './Llenar';
import { MisEmpresas } from './MisEmpresas';
import { ReporteSumado } from './ReporteSumado';
import { useRuta } from './ruta';
import { ContextoDeSesion, recordar, sesionGuardada } from './sesion';
import { Tablero } from './Tablero';
import type { Rol, Sesion } from './tipos';
import { Usuarios } from './Usuarios';

export function App() {
  const [sesion, setSesion] = useState(() => sesionGuardada());
  const [motivo, setMotivo] = useState('');

  const cambiar = useCallback((nueva: Sesion | null, porque = '') => {
    recordar(nueva);
    setSesion(nueva);
    setMotivo(porque);
  }, []);
  const contexto = useMemo(() => {
    if (!sesion) return null;
    const salir = (porque?: string) => cambiar(null, porque);
    return { usuario: sesion.usuario, salir, api: crearApi(sesion.token, () => salir('Tu sesión terminó. Vuelve a entrar.')) };
  }, [sesion, cambiar]);

  if (!contexto) return <Ingreso motivo={motivo} alEntrar={cambiar} />;
  return <ContextoDeSesion value={contexto}><Pantalla rol={contexto.usuario.rol} /></ContextoDeSesion>;
}

function Pantalla({ rol }: { rol: Rol }) {
  const [nombre, dato = ''] = useRuta();
  if (nombre === 'clave') return <CambiarClave />;
  if (nombre === 'reporte') return <ReporteSumado key={dato} id={dato} />;
  const propia = rol === 'Administrador' && deAdministracion(nombre, dato);
  if (propia) return propia;
  if (rol !== 'Medico') return <Tablero mes={nombre === 'mes' ? dato : ''} />;
  return nombre === 'entrega' ? <Llenar key={dato} id={dato} /> : <MisEmpresas />;
}

function deAdministracion(lugar: string | undefined, dato: string) {
  if (lugar === 'usuarios') return <Usuarios />;
  if (lugar !== 'empresas') return null;
  if (!dato) return <Empresas />;
  return dato === 'nueva' ? <EmpresaNueva /> : <FichaEmpresa key={dato} id={dato} />;
}

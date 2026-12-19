import { useCallback, useMemo, useState } from 'react';
import { crearApi } from './api';
import { EmpresaNueva, Empresas } from './Empresas';
import { FichaEmpresa } from './FichaEmpresa';
import { CambiarClave } from './CambiarClave';
import { Ingreso } from './Ingreso';
import { Llenar } from './Llenar';
import { MisEmpresas } from './MisEmpresas';
import { Pie } from './Pie';
import { ReporteDeEmpresa } from './ReporteDeEmpresa';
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

  return (
    <>
      {contexto ? <ContextoDeSesion value={contexto}><Pantalla rol={contexto.usuario.rol} /></ContextoDeSesion> : <Ingreso motivo={motivo} alEntrar={cambiar} />}
      <Pie />
    </>
  );
}

function Pantalla({ rol }: { rol: Rol }) {
  const [nombre, dato = '', detalle = '', elegidas = ''] = useRuta();
  if (nombre === 'clave') return <CambiarClave />;
  if (nombre === 'reporte') return <ReporteSumado key={dato} id={dato} />;
  if (nombre === 'entrega' && rol !== 'Supervisor') return <Llenar key={dato} id={dato} />;
  if (rol === 'Medico') return <MisEmpresas />;
  if (nombre === 'empresas') return deEmpresas(dato);
  if (nombre === 'empresa') return <ReporteDeEmpresa key={dato} id={dato} mes={detalle} elegidas={elegidas} />;
  if (nombre === 'usuarios' && rol === 'Administrador') return <Usuarios />;
  return <Tablero mes={nombre === 'mes' ? dato : ''} vista={nombre === 'mes' && detalle !== 'empresas' ? 'orden' : 'empresa'} />;
}

function deEmpresas(dato: string) {
  if (!dato) return <Empresas />;
  return dato === 'nueva' ? <EmpresaNueva /> : <FichaEmpresa key={dato} id={dato} />;
}

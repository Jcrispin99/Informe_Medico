import { useState } from 'react';
import { rango } from './fechas';
import type { Cambiar } from './FichaEmpresa';
import { type Entrada, Formulario, type Valores } from './Formulario';
import type { Empresa, Orden } from './tipos';

type Dato = 'numero' | 'titularId' | 'fechaContratacion' | 'fechaFin';

/** Las órdenes de servicio. Su titular llena los datos de toda la empresa. */
export function OrdenesDeEmpresa({ empresa, cambiar }: { empresa: Empresa; cambiar: Cambiar }) {
  const [abierta, setAbierta] = useState<number | 'nueva' | null>(null);
  const cerrar = () => setAbierta(null);
  const titulares = [...new Map(empresa.medicos.map((a) => [a.medico.id, { valor: a.medico.id, texto: a.medico.nombre }])).values()];
  const entradas = (orden?: Orden): Entrada<Dato>[] => [
    { nombre: 'numero', etiqueta: 'Número de orden', valor: orden?.numero ?? null },
    { nombre: 'titularId', etiqueta: 'Médico titular', valor: orden?.titular.id ?? null, opciones: titulares, ayuda: 'Llena los datos de toda la empresa. Debe atenderla hasta que termine la orden.' },
    { nombre: 'fechaContratacion', etiqueta: 'Fecha de contratación', tipo: 'date', valor: orden?.fechaContratacion ?? null },
    { nombre: 'fechaFin', etiqueta: 'Fecha de fin', tipo: 'date', opcional: true, valor: orden?.fechaFin ?? null },
  ];
  const guardar = (metodo: 'POST' | 'PUT', ruta: string) => async ({ titularId, ...resto }: Valores<Dato>) => {
    await cambiar(metodo, ruta, { ...resto, titularId: Number(titularId) });
    cerrar();
  };

  if (!titulares.length) return <p>Primero asigna un médico a la empresa: uno de ellos será el titular de la orden.</p>;
  return (
    <>
      <p className="suave">Solo puede haber una orden vigente. Para renovarla, ponle fecha de fin a la actual y agrega la nueva.</p>
      <ul className="lista">
        {empresa.ordenes.map((o) => (
          <li key={o.id} className="parte">
            <div className="renglon">
              <span><strong>{o.numero}</strong><small>Titular: {o.titular.nombre}. {rango(o.fechaContratacion, o.fechaFin)}</small></span>
              <button type="button" className="boton" aria-label={`Cambiar la orden ${o.numero}`} onClick={() => setAbierta(o.id)}>Cambiar</button>
            </div>
            {abierta === o.id && <Formulario entradas={entradas(o)} boton="Guardar la orden" cancelar={cerrar} guardar={guardar('PUT', `/ordenes/${o.id}`)} />}
          </li>
        ))}
      </ul>
      {abierta === 'nueva'
        ? <Formulario entradas={entradas()} boton="Guardar la orden" cancelar={cerrar} guardar={guardar('POST', '/ordenes')} />
        : <div className="botones"><button type="button" className="boton principal" onClick={() => setAbierta('nueva')}>Agregar una orden</button></div>}
    </>
  );
}

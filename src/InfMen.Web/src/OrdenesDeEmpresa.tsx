import { useState } from 'react';
import { rango } from './fechas';
import type { Cambiar } from './FichaEmpresa';
import { type Entrada, Formulario, type Valores } from './Formulario';
import type { Empresa, Orden } from './tipos';

type Dato = 'numero' | 'titularId' | 'fechaContratacion' | 'fechaFin';

/** Las órdenes de servicio. El titular de cada una llena los datos de toda la orden, y se puede elegir después. */
export function OrdenesDeEmpresa({ empresa, cambiar }: { empresa: Empresa; cambiar: Cambiar }) {
  const [abierta, setAbierta] = useState<number | 'nueva' | null>(null);
  const cerrar = () => setAbierta(null);
  /** Quienes atienden esa orden. Una nueva solo la atienden los que atienden todas. */
  const titulares = (orden?: Orden) => {
    const suyos = empresa.medicos.filter((a) => !a.ordenes.length || (orden && a.ordenes.includes(orden.id)));
    return [...new Map(suyos.map((a) => [a.medico.id, { valor: a.medico.id, texto: a.medico.nombre }])).values()];
  };
  const entradas = (orden?: Orden): Entrada<Dato>[] => [
    { nombre: 'numero', etiqueta: 'Número de orden', valor: orden?.numero ?? null },
    { nombre: 'fechaContratacion', etiqueta: 'Fecha de contratación', tipo: 'date', valor: orden?.fechaContratacion ?? null },
    { nombre: 'fechaFin', etiqueta: 'Fecha de fin', tipo: 'date', opcional: true, valor: orden?.fechaFin ?? null },
    ...(titulares(orden).length ? [{ nombre: 'titularId' as const, etiqueta: 'Médico titular', opcional: true, valor: orden?.titular?.id ?? null, opciones: titulares(orden), ayuda: 'Llena los datos de toda la orden, como trabajadores y accidentes. Debe atenderla hasta que termine. Sin titular, la orden no abre su mes.' }] : []),
  ];
  const pie = (orden?: Orden) => !titulares(orden).length && <p className="suave">Cuando asignes a sus médicos, vuelve aquí para elegir quién es el titular. Hasta entonces, la orden no abre su mes.</p>;
  const guardar = (metodo: 'POST' | 'PUT', ruta: string) => async ({ titularId, ...resto }: Valores<Dato>) => {
    await cambiar(metodo, ruta, { ...resto, titularId: titularId ? Number(titularId) : null });
    cerrar();
  };

  return (
    <>
      <p className="suave">Cada orden tiene su propio reporte del mes, y puede haber varias a la vez. Para renovar una, ponle fecha de fin y agrega la nueva.</p>
      <ul className="lista">
        {empresa.ordenes.map((o) => (
          <li key={o.id} className="parte">
            <div className="renglon">
              <span><strong>{o.numero}</strong><small className={o.titular ? undefined : 'atento'}>{o.titular ? `Titular: ${o.titular.nombre}` : 'Sin titular: no abre su mes'}. {rango(o.fechaContratacion, o.fechaFin)}</small></span>
              <button type="button" className="boton" aria-label={`Cambiar la orden ${o.numero}`} onClick={() => setAbierta(o.id)}>Cambiar</button>
            </div>
            {abierta === o.id && <Formulario entradas={entradas(o)} pie={pie(o)} boton="Guardar la orden" cancelar={cerrar} guardar={guardar('PUT', `/ordenes/${o.id}`)} />}
          </li>
        ))}
      </ul>
      {abierta === 'nueva'
        ? <Formulario entradas={entradas()} pie={pie()} boton="Guardar la orden" cancelar={cerrar} guardar={guardar('POST', '/ordenes')} />
        : <div className="botones"><button type="button" className="boton principal" onClick={() => setAbierta('nueva')}>Agregar una orden</button></div>}
    </>
  );
}

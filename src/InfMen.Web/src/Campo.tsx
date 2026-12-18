import type { Escrito, Fila } from './hoja';

const LARGO_TEXTO = 500;

interface Datos { fila: Fila; mes: string; bloqueado: boolean; alEscribir: (escrito: Escrito) => void }

/** Un indicador: cuánto hubo, qué contar, el mes anterior y, si hace falta, el detalle. */
export function Campo({ fila, mes, bloqueado, alEscribir }: Datos) {
  const { codigo, nombre, queContar, cantidad, detalle, llevaDetalle, mesAnterior, falta } = fila;
  const id = `c${codigo}`;
  const malEscrito = falta === 'formato';
  const porLlenar = malEscrito || falta === 'cantidad';
  return (
    <div className="campo">
      <div className="campo-fila">
        <div className="campo-nombre"><label htmlFor={id}>{nombre}</label><small id={`${id}-ayuda`}>{queContar}</small></div>
        <small className="anterior">{mes}. {mesAnterior?.toLocaleString('es-PE') ?? '—'}</small>
        <input
          id={id} className={`cantidad ${porLlenar ? 'atento' : ''}`} inputMode="numeric" autoComplete="off" value={cantidad} disabled={bloqueado}
          data-falta={porLlenar || undefined} aria-invalid={malEscrito} aria-describedby={`${id}-ayuda ${id}-error`}
          onChange={(e) => alEscribir({ cantidad: e.target.value, detalle })}
        />
      </div>
      {malEscrito && <p id={`${id}-error`} className="error">Escribe un número entero, de 0 a 1 000 000. Así como está no se guarda.</p>}
      {llevaDetalle && (
        <input
          className="detalle" aria-label={`Detalle de ${nombre}`} placeholder="Escribe cuál. Sin nombres ni DNI" maxLength={LARGO_TEXTO} value={detalle} disabled={bloqueado} data-falta={falta === 'detalle' || undefined}
          onChange={(e) => alEscribir({ cantidad, detalle: e.target.value })}
        />
      )}
    </div>
  );
}

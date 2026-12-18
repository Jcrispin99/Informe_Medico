import { enFrase, type Escrito, explicacionDe, type Explicaciones, type Fila } from './hoja';

const LARGO_TEXTO = 500;

interface Datos {
  fila: Fila; mes: string; bloqueado: boolean; explicaciones: Explicaciones;
  alEscribir: (escrito: Escrito) => void; alExplicar: (regla: string, texto: string) => void;
}

/** Un indicador: cuánto hubo, qué contar, el mes anterior y, si hace falta, el detalle o la explicación. */
export function Campo({ fila, mes, bloqueado, explicaciones, alEscribir, alExplicar }: Datos) {
  const { codigo, nombre, queContar, cantidad, detalle, llevaDetalle, mesAnterior, falta, aviso } = fila;
  const id = `c${codigo}`;
  const explicacion = aviso ? explicacionDe(aviso, explicaciones) : '';
  return (
    <div className="campo">
      <div className="campo-fila">
        <div className="campo-nombre"><label htmlFor={id}>{nombre}</label><small id={`${id}-ayuda`}>{queContar}</small></div>
        <small className="anterior">{mes}. {mesAnterior?.toLocaleString('es-PE') ?? '—'}</small>
        <input
          id={id} className={`cantidad ${falta === 'cantidad' || falta === 'formato' || aviso ? 'atento' : ''}`} inputMode="numeric" autoComplete="off" value={cantidad} disabled={bloqueado}
          data-falta={falta === 'cantidad' || falta === 'formato' || (aviso && !explicacion) || undefined} aria-invalid={falta === 'formato'} aria-describedby={`${id}-ayuda${falta === 'formato' ? ` ${id}-error` : ''}`}
          onChange={(e) => alEscribir({ cantidad: e.target.value, detalle })}
        />
      </div>
      {falta === 'formato' && <p id={`${id}-error`} className="error">Escribe un número entero, de 0 a 1 000 000. Así como está no se guarda.</p>}
      {llevaDetalle && (
        <input
          className="detalle" aria-label={`Detalle de ${nombre}`} placeholder="Escribe cuál. Sin nombres ni DNI" maxLength={LARGO_TEXTO} value={detalle} disabled={bloqueado} data-falta={falta === 'detalle' || undefined}
          onChange={(e) => alEscribir({ cantidad, detalle: e.target.value })}
        />
      )}
      {aviso && (
        <div className="explicar">
          <label htmlFor={`${id}-porque`}><strong>{aviso.mensaje}</strong> {enFrase('Mira también', aviso.tambien)} Corrígelo o escribe por qué está bien.</label>
          <textarea id={`${id}-porque`} rows={2} maxLength={LARGO_TEXTO} value={explicacion} disabled={bloqueado} onChange={(e) => alExplicar(aviso.regla, e.target.value)} />
        </div>
      )}
    </div>
  );
}

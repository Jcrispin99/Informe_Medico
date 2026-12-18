using InfMen.Dominio.Comun;

namespace InfMen.Api.Comun;

/// <summary>La fecha de hoy en Perú, sin importar dónde esté el servidor.</summary>
public sealed class Calendario(TimeProvider reloj)
{
    // Perú no tiene horario de verano. Buscar la zona por nombre falla en los servidores que no la traen.
    private static readonly TimeSpan Peru = TimeSpan.FromHours(-5);

    public DateTimeOffset Ahora => reloj.GetUtcNow();
    public DateOnly Hoy => DateOnly.FromDateTime(Ahora.ToOffset(Peru).DateTime);

    /// <summary>El mes en curso: ya se puede ir llenando.</summary>
    public Mes MesActual => Mes.De(Hoy);

    /// <summary>El mes que se está reportando: el último que ya terminó.</summary>
    public Mes MesPorReportar => MesActual.Anterior;
}

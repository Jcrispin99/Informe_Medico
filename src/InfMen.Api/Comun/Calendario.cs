using InfMen.Dominio.Comun;

namespace InfMen.Api.Comun;

/// <summary>La fecha de hoy en Perú, sin importar dónde esté el servidor.</summary>
public sealed class Calendario(TimeProvider reloj)
{
    private static readonly TimeZoneInfo Lima = TimeZoneInfo.FindSystemTimeZoneById("America/Lima");

    public DateTimeOffset Ahora => reloj.GetUtcNow();
    public DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(Ahora, Lima).DateTime);

    /// <summary>El mes que se está reportando: el último que ya terminó.</summary>
    public Mes MesPorReportar => Mes.De(Hoy).Anterior;
}

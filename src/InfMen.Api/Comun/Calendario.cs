namespace InfMen.Api.Comun;

/// <summary>La fecha de hoy en Perú, sin importar dónde esté el servidor.</summary>
public sealed class Calendario(TimeProvider reloj)
{
    private static readonly TimeZoneInfo Lima = TimeZoneInfo.FindSystemTimeZoneById("America/Lima");

    public DateOnly Hoy => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), Lima).DateTime);
}

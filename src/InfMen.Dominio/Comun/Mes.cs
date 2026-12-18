using System.Globalization;

namespace InfMen.Dominio.Comun;

/// <summary>Un mes de un año. Se escribe «2026-11».</summary>
public sealed record Mes
{
    public const int Largo = 7;
    private const string Formato = "yyyy-MM";
    private const int DiaLimite = 5;
    private const int PrimerAnio = 2000;

    private Mes(DateOnly primero) => Primero = primero;

    public DateOnly Primero { get; }
    public DateOnly Ultimo => Primero.AddMonths(1).AddDays(-1);

    /// <summary>Hasta cuándo se espera el envío: el día 5 del mes siguiente. Es solo un aviso.</summary>
    public DateOnly Limite => Ultimo.AddDays(DiaLimite);

    public Mes Anterior => new(Primero.AddMonths(-1));
    public Periodo Periodo => new(Primero, Ultimo);

    public static Mes De(DateOnly dia) => new(new DateOnly(dia.Year, dia.Month, 1));

    public static Mes Crear(string? texto) =>
        DateOnly.TryParseExact(texto?.Trim(), Formato, CultureInfo.InvariantCulture, DateTimeStyles.None, out var primero) && primero.Year >= PrimerAnio
            ? new Mes(primero)
            : throw new ReglaIncumplidaException("El mes debe escribirse así: 2026-11.");

    public override string ToString() => Primero.ToString(Formato, CultureInfo.InvariantCulture);
}

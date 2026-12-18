namespace InfMen.Dominio.Reportes;

/// <summary>Un dato que nadie escribe. Sin valor, faltan datos o el divisor es 0.</summary>
public sealed record Calculado(string Nombre, string Unidad, decimal? Valor);

public static class Calculados
{
    private static readonly (string Codigo, string Nombre)[] Cronicas =
    [
        ("4.1", "sobrepeso"), ("4.2", "obesidad"), ("4.3", "dislipidemia"), ("4.4", "diabetes"), ("4.5", "hipertensión"), ("4.6", "RC elevado")
    ];

    public static IReadOnlyList<Calculado> De(Func<string, long?> valor) =>
    [
        new("Total de exámenes preocupacionales", "exámenes", valor.Suma(Grupos.Preocupacionales)),
        new("Total de exámenes anuales", "exámenes", valor.Suma(Grupos.Anuales)),
        new("Cumplimiento de exámenes de retiro", "%", Porcentaje(valor("1.3.3"), valor("1.3.2"))),
        new("Total de días de descanso", "días", valor.Suma(Grupos.DiasDeDescanso)),
        .. Cronicas.Select(c => new Calculado($"Trabajadores con {c.Nombre}", "%", Porcentaje(valor(c.Codigo), valor(Grupos.Trabajadores))))
    ];

    private static decimal? Porcentaje(long? parte, long? total) =>
        parte is { } p && total is > 0 and { } t ? Math.Round(100m * p / t, 1, MidpointRounding.AwayFromZero) : null;
}

namespace InfMen.Dominio.Reportes;

/// <summary>Un dato que nadie escribe. Sin valor, faltan datos o el divisor es 0.</summary>
public sealed record Calculado(string Nombre, string Unidad, decimal? Valor);

/// <summary>Cómo salieron los exámenes de un tipo. Nulo es que nadie lo llenó.</summary>
public sealed record Resultado(string Nombre, long? Aptos, long? ConRestriccion, long? NoAptos);

public static class Calculados
{
    private static readonly (string Codigo, string Nombre)[] Enfermedades =
    [
        ("4.1", "sobrepeso"), ("4.2", "obesidad"), ("4.3", "dislipidemia"), ("4.4", "diabetes"), ("4.5", "hipertensión"), ("4.6", "RC elevado")
    ];

    public static IReadOnlyList<Calculado> De(Func<string, long?> valor) =>
    [
        new("Total de exámenes preocupacionales", "exámenes", valor.Suma(Grupos.Preocupacionales)),
        new("Total de exámenes anuales", "exámenes", valor.Suma(Grupos.Anuales)),
        new("Cumplimiento de exámenes de retiro", "%", Porcentaje(valor(Grupos.RetirosHechos), valor(Grupos.RetirosProgramados))),
        new("Total de días de descanso", "días", valor.Suma(Grupos.DiasDeDescanso)),
        .. Cronicas(valor).Select(c => c with { Nombre = $"Trabajadores con {c.Nombre}" })
    ];

    /// <summary>Qué parte de los trabajadores tiene cada enfermedad crónica.</summary>
    public static IReadOnlyList<Calculado> Cronicas(Func<string, long?> valor) =>
        [.. Enfermedades.Select(e => new Calculado(e.Nombre, "%", Porcentaje(valor(e.Codigo), valor(Grupos.Trabajadores))))];

    public static IReadOnlyList<Resultado> Resultados(Func<string, long?> valor) =>
    [
        new("Preocupacionales", valor(Grupos.Preocupacionales[0]), valor(Grupos.Preocupacionales[1]), valor(Grupos.Preocupacionales[2])),
        new("Anuales", valor(Grupos.Anuales[0]), valor(Grupos.Anuales[1]), valor(Grupos.Anuales[2]))
    ];

    private static decimal? Porcentaje(long? parte, long? total) =>
        parte is { } p && total is > 0 and { } t ? Math.Round(100m * p / t, 1, MidpointRounding.AwayFromZero) : null;
}

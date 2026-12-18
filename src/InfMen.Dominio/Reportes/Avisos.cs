namespace InfMen.Dominio.Reportes;

/// <summary>Los códigos son los indicadores que conviene revisar.</summary>
public sealed record Aviso(string Regla, string Mensaje, IReadOnlyList<string> Codigos);

/// <summary>
/// Números que no cuadran entre sí (reglas A1 a A9 de PLAN.md). No impiden enviar: pueden tener una buena razón.
/// Mientras falte alguno de los datos que compara, la regla no dice nada.
/// </summary>
public static class Avisos
{
    /// <summary>Ninguna de las partes, que pueden ser sumas, debería pasar del total.</summary>
    private sealed record Tope(string Regla, string Mensaje, string[][] Partes, string[] Total);

    private const decimal CambioQueLlamaLaAtencion = 0.30m;

    private static readonly Tope[] Topes =
    [
        new("A1", "Hay más exámenes de retiro programados que trabajadores cesados.", [["1.3.2"]], ["1.3.1"]),
        new("A2", "Hay más exámenes de retiro ejecutados que programados.", [["1.3.3"]], ["1.3.2"]),
        new("A3", "Hay más hallazgos que exámenes preocupacionales.",
            [["2.1.1"], ["2.2.1"], ["2.3.1"], ["2.4.1"], ["2.5.1"]], Grupos.Preocupacionales),
        new("A4", "Hay más hallazgos que exámenes anuales.",
            [["2.1.2"], ["2.1.3"], ["2.2.2"], ["2.2.3"], ["2.3.2"], ["2.4.2"], ["2.4.3"], ["2.5.2"]], Grupos.Anuales),
        new("A5", "Hay más casos que trabajadores en la empresa.",
            [["3.1"], ["4.1"], ["4.2"], ["4.3"], ["4.4"], ["4.5"], ["4.6"], ["4.1", "4.2"]], [Grupos.Trabajadores]),
        new("A6", "Hay más casos nuevos de enfermedad profesional que casos en total.", [["3.2", "3.3"]], ["3.1"])
    ];

    public static IReadOnlyList<Aviso> Revisar(Func<string, long?> valor, long? trabajadoresMesAnterior) =>
        [.. RevisarTopes(valor), .. RevisarDescansos(valor), .. RevisarTrabajadores(valor(Grupos.Trabajadores), trabajadoresMesAnterior)];

    private static IEnumerable<Aviso> RevisarTopes(Func<string, long?> valor) =>
        from tope in Topes
        let pasados = tope.Partes.Where(parte => valor.Suma(parte) > valor.Suma(tope.Total)).ToList()
        where pasados.Count > 0
        select new Aviso(
            tope.Regla, $"{tope.Mensaje} Revisa {string.Join(", ", pasados.Select(parte => string.Join(" + ", parte)))}.", [.. pasados.SelectMany(parte => parte).Distinct()]);

    private static IEnumerable<Aviso> RevisarDescansos(Func<string, long?> valor)
    {
        if (valor.Suma(Grupos.DiasDeDescanso) > 0 && valor("6.6") == 0)
            yield return new Aviso("A7", "Hay días de descanso médico, pero ningún descanso. Revisa 6.6.", ["6.6"]);
        if (valor("6.3") > 0 && valor("8.1") == 0)
            yield return new Aviso("A8", "Hay días de descanso por accidente de trabajo, pero ningún accidente. Revisa 6.3 y 8.1.", ["6.3", "8.1"]);
    }

    private static IEnumerable<Aviso> RevisarTrabajadores(long? ahora, long? antes)
    {
        if (antes > 0 && Math.Abs(ahora - antes ?? 0) > antes * CambioQueLlamaLaAtencion)
            yield return new Aviso("A9", $"El total de trabajadores pasó de {antes} a {ahora}. Revisa {Grupos.Trabajadores}.", [Grupos.Trabajadores]);
    }
}

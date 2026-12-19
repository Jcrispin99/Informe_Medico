namespace InfMen.Dominio.Reportes;

/// <summary>Indicadores que se usan juntos en los cálculos.</summary>
public static class Grupos
{
    public const string Trabajadores = "0.2";
    public static readonly string[] Preocupacionales = ["1.1.1", "1.1.2", "1.1.3"];
    public static readonly string[] Anuales = ["1.2.1", "1.2.2", "1.2.3"];

    /// <summary>De ingreso, anuales y de retiro, ya realizados.</summary>
    public static readonly string[] ExamenesHechos = [.. Preocupacionales, .. Anuales, RetirosHechos];
    public const string RetirosProgramados = "1.3.2";
    public const string RetirosHechos = "1.3.3";
    public static readonly string[] DiasDeDescanso = ["6.1", "6.2", "6.3", "6.4", "6.5"];

    /// <summary>Todo lo que entra en <see cref="Cifras"/>.</summary>
    public static readonly string[] DeCifras = [Trabajadores, .. ExamenesHechos, .. DiasDeDescanso, RetirosProgramados];

    /// <summary>Nulo si falta alguno: una suma a medias engaña.</summary>
    public static long? Suma(this Func<string, long?> valor, string[] codigos) =>
        codigos.Aggregate((long?)0, (suma, codigo) => suma + valor(codigo));

    /// <summary>La suma de lo que hay, para seguir cómo va un mes. Nulo solo si no hay nada.</summary>
    public static long? LoQueHay(this IEnumerable<long?> valores) =>
        valores.Aggregate((long?)null, (suma, valor) => valor is null ? suma : (suma ?? 0) + valor);
}

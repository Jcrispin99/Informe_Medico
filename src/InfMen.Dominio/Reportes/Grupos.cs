namespace InfMen.Dominio.Reportes;

/// <summary>Indicadores que se usan juntos en avisos y cálculos.</summary>
public static class Grupos
{
    public const string Trabajadores = "0.2";
    public static readonly string[] Preocupacionales = ["1.1.1", "1.1.2", "1.1.3"];
    public static readonly string[] Anuales = ["1.2.1", "1.2.2", "1.2.3"];

    /// <summary>De ingreso, anuales y de retiro, ya realizados.</summary>
    public static readonly string[] ExamenesHechos = [.. Preocupacionales, .. Anuales, "1.3.3"];
    public static readonly string[] DiasDeDescanso = ["6.1", "6.2", "6.3", "6.4", "6.5"];

    /// <summary>Nulo si falta alguno: una suma a medias engaña.</summary>
    public static long? Suma(this Func<string, long?> valor, string[] codigos) =>
        codigos.Aggregate((long?)0, (suma, codigo) => suma + valor(codigo));
}

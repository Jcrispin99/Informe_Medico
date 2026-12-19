using InfMen.Dominio.Reportes;

namespace InfMen.Pruebas;

/// <summary>Los totales y porcentajes que nadie escribe. Sección 4 de PLAN.md.</summary>
public sealed class CalculadosPruebas
{
    private static Func<string, long?> Valores(string texto)
    {
        var valores = texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => v.Split('=')).ToDictionary(v => v[0], v => long.Parse(v[1]));
        return codigo => valores.TryGetValue(codigo, out var valor) ? valor : null;
    }

    [Fact]
    public void Calcula_totales_y_porcentajes()
    {
        var calculados = Calculados.De(Valores(
            "1.1.1=10 1.1.2=2 1.1.3=1 1.2.1=20 1.2.2=3 1.2.3=2 1.3.2=3 1.3.3=2 6.1=1 6.2=2 6.3=3 6.4=4 6.5=5 0.2=200 4.1=50 4.2=1 4.3=0 4.4=3 4.5=4 4.6=5"));

        Assert.Equal([13, 25, 66.7m, 15, 25, 0.5m, 0, 1.5m, 2, 2.5m], calculados.Select(c => c.Valor));
        Assert.Equal(
            [
                "Total de exámenes preocupacionales (exámenes)", "Total de exámenes anuales (exámenes)", "Cumplimiento de exámenes de retiro (%)",
                "Total de días de descanso (días)", "Trabajadores con sobrepeso (%)", "Trabajadores con obesidad (%)", "Trabajadores con dislipidemia (%)",
                "Trabajadores con diabetes (%)", "Trabajadores con hipertensión (%)", "Trabajadores con RC elevado (%)"
            ],
            calculados.Select(c => $"{c.Nombre} ({c.Unidad})"));
    }

    [Fact]
    public void Sin_datos_o_con_divisor_cero_no_inventa_un_resultado()
    {
        Assert.All(Calculados.De(_ => null), c => Assert.Null(c.Valor));
        Assert.Null(Calculados.De(Valores("1.3.2=0 1.3.3=0")).Single(c => c.Nombre.Contains("retiro")).Valor);
    }

    [Fact]
    public void Las_cifras_suman_lo_que_hay_aunque_falte_algo()
    {
        Assert.Equal(new Cifras(200, 7, 3, 5, null), Cifras.De(Valores("0.2=200 1.1.1=3 1.2.3=4 6.1=1 6.5=2 6.6=9 1.3.2=5")));
        Assert.Equal(new Cifras(null, 2, null, null, 2), Cifras.De(Valores("1.3.3=2")));
        Assert.Equal(new Cifras(null, null, null, null, null), Cifras.De(_ => null));
    }

    [Fact]
    public void Los_resultados_separan_los_examenes_por_como_salieron() =>
        Assert.Equal(
            [new Resultado("Preocupacionales", 1, 2, null), new Resultado("Anuales", null, 5, 6)],
            Calculados.Resultados(Valores("1.1.1=1 1.1.2=2 1.2.2=5 1.2.3=6")));
}

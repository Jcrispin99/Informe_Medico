using InfMen.Dominio.Reportes;

namespace InfMen.Pruebas;

/// <summary>Los avisos A1 a A9 de la sección 5 de PLAN.md.</summary>
public sealed class AvisosPruebas
{
    private static Func<string, long?> Valores(string texto)
    {
        var valores = texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => v.Split('=')).ToDictionary(v => v[0], v => long.Parse(v[1]));
        return codigo => valores.TryGetValue(codigo, out var valor) ? valor : null;
    }

    private static string Reglas(string valores, long? anterior = null) =>
        string.Join(" ", Avisos.Revisar(Valores(valores), anterior).Select(a => a.Regla));

    [Theory]
    [InlineData("1.3.2=3 1.3.1=2", "A1")]
    [InlineData("1.3.2=2 1.3.1=2", "")]
    [InlineData("1.3.3=3 1.3.2=2", "A2")]
    [InlineData("1.3.3=2 1.3.2=2", "")]
    [InlineData("1.1.1=1 1.1.2=1 1.1.3=1 2.1.1=4", "A3")]
    [InlineData("1.1.1=1 1.1.2=1 1.1.3=1 2.1.1=3 2.2.1=3 2.3.1=3 2.4.1=3 2.5.1=3", "")]
    [InlineData("1.2.1=1 1.2.2=1 1.2.3=1 2.4.3=4", "A4")]
    [InlineData("1.2.1=1 1.2.2=1 1.2.3=1 2.1.2=3 2.1.3=3 2.2.2=3 2.2.3=3 2.3.2=3 2.4.2=3 2.4.3=3 2.5.2=3", "")]
    [InlineData("0.2=10 3.1=11", "A5")]
    [InlineData("0.2=10 4.1=6 4.2=5", "A5")]
    [InlineData("0.2=10 3.1=10 4.1=5 4.2=5 4.3=10 4.4=10 4.5=10 4.6=10", "")]
    [InlineData("3.2=1 3.3=2 3.1=2", "A6")]
    [InlineData("3.2=1 3.3=1 3.1=2", "")]
    [InlineData("6.1=0 6.2=1 6.3=0 6.4=0 6.5=0 6.6=0", "A7")]
    [InlineData("6.1=0 6.2=1 6.3=0 6.4=0 6.5=0 6.6=1", "")]
    [InlineData("6.1=0 6.2=0 6.3=0 6.4=0 6.5=0 6.6=0", "")]
    [InlineData("6.3=1 8.1=0", "A8")]
    [InlineData("6.3=1 8.1=1", "")]
    [InlineData("6.3=0 8.1=0", "")]
    public void Avisa_solo_cuando_los_numeros_no_cuadran(string valores, string esperado) => Assert.Equal(esperado, Reglas(valores));

    [Theory]
    [InlineData("2.1.1")]
    [InlineData("2.2.1")]
    [InlineData("2.3.1")]
    [InlineData("2.4.1")]
    [InlineData("2.5.1")]
    public void A3_mira_cada_vigilancia_preocupacional(string codigo)
    {
        var aviso = Assert.Single(Avisos.Revisar(Valores($"1.1.1=0 1.1.2=0 1.1.3=0 {codigo}=1"), null));
        Assert.Equal("A3", aviso.Regla);
        Assert.Contains(codigo, aviso.Mensaje);
    }

    [Theory]
    [InlineData("2.1.2")]
    [InlineData("2.1.3")]
    [InlineData("2.2.2")]
    [InlineData("2.2.3")]
    [InlineData("2.3.2")]
    [InlineData("2.4.2")]
    [InlineData("2.4.3")]
    [InlineData("2.5.2")]
    public void A4_mira_cada_vigilancia_periodica(string codigo) => Assert.Equal("A4", Reglas($"1.2.1=0 1.2.2=0 1.2.3=0 {codigo}=1"));

    [Theory]
    [InlineData("3.1")]
    [InlineData("4.1")]
    [InlineData("4.2")]
    [InlineData("4.3")]
    [InlineData("4.4")]
    [InlineData("4.5")]
    [InlineData("4.6")]
    public void A5_mira_cada_condicion_contra_el_total_de_trabajadores(string codigo) => Assert.Equal("A5", Reglas($"0.2=0 {codigo}=1"));

    [Theory]
    [InlineData(100, 131, "A9")]
    [InlineData(100, 130, "")]
    [InlineData(100, 70, "")]
    [InlineData(100, 69, "A9")]
    [InlineData(0, 5, "")]
    [InlineData(null, 5, "")]
    public void A9_compara_el_total_de_trabajadores_con_el_mes_anterior(int? anterior, int ahora, string esperado) =>
        Assert.Equal(esperado, Reglas($"0.2={ahora}", anterior));

    [Theory]
    [InlineData("1.3.2=3 1.3.1=2", "Hay más .+ Revisa 1.3.2.")]
    [InlineData("1.3.3=3 1.3.2=2", "Hay más .+ Revisa 1.3.3.")]
    [InlineData("1.1.1=0 1.1.2=0 1.1.3=0 2.1.1=1 2.5.1=1", "Hay más .+ Revisa 2.1.1, 2.5.1.")]
    [InlineData("1.2.1=0 1.2.2=0 1.2.3=0 2.1.2=1", "Hay más .+ Revisa 2.1.2.")]
    [InlineData("0.2=100 4.1=60 4.2=50", "Hay más .+ Revisa 4.1 \\+ 4.2.")]
    [InlineData("3.2=1 3.3=2 3.1=2", "Hay más .+ Revisa 3.2 \\+ 3.3.")]
    [InlineData("6.1=0 6.2=1 6.3=0 6.4=0 6.5=0 6.6=0", "Hay días .+ Revisa 6.6.")]
    [InlineData("6.3=1 8.1=0", "Hay días .+ Revisa 6.3 y 8.1.")]
    [InlineData("0.2=200", "pasó de 100 a 200. Revisa 0.2.")]
    public void Cada_aviso_dice_que_pasa_y_donde_mirar(string valores, string mensaje) =>
        Assert.Matches($"{mensaje}$", Assert.Single(Avisos.Revisar(Valores(valores), 100)).Mensaje);

    [Theory]
    [InlineData("1.3.2=3 1.3.1=2", "1.3.2")]
    [InlineData("1.1.1=0 1.1.2=0 1.1.3=0 2.1.1=1 2.5.1=1", "2.1.1 2.5.1")]
    [InlineData("0.2=100 4.1=60 4.2=50", "4.1 4.2")]
    [InlineData("0.2=100 4.1=101 4.2=0", "4.1 4.2")]
    [InlineData("6.1=0 6.2=1 6.3=0 6.4=0 6.5=0 6.6=0", "6.6")]
    [InlineData("6.3=1 8.1=0", "6.3 8.1")]
    [InlineData("0.2=200", "0.2")]
    public void Cada_aviso_da_los_codigos_por_revisar_sin_repetir(string valores, string codigos) =>
        Assert.Equal(codigos, string.Join(" ", Assert.Single(Avisos.Revisar(Valores(valores), 100)).Codigos));

    [Fact]
    public void Mientras_falte_un_dato_no_avisa() => Assert.Equal("", Reglas("1.1.1=0 1.1.2=0 2.1.1=9 3.1=5 1.3.2=4 6.2=3 6.3=1", 10));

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
}

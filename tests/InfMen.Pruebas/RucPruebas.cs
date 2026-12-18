using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;

namespace InfMen.Pruebas;

public sealed class RucPruebas
{
    private static int _siguiente = 2012345678;

    /// <summary>Un RUC válido que ninguna otra prueba usa.</summary>
    public static string Nuevo()
    {
        var diez = Interlocked.Increment(ref _siguiente);
        return Enumerable.Range(0, 10).Select(d => $"{diez}{d}").Single(EsValido);
    }

    private static bool EsValido(string texto)
    {
        try { return Ruc.Crear(texto).Valor == texto; }
        catch (ReglaIncumplidaException) { return false; }
    }

    [Theory]
    [InlineData("20131312955")] // SUNAT
    [InlineData("20100070970")]
    [InlineData("20123456786")]
    [InlineData(" 20131312955 ")]
    public void Acepta_los_validos(string texto) => Assert.Equal(texto.Trim(), Ruc.Crear(texto).Valor);

    [Theory]
    [InlineData(null, "11 dígitos")]
    [InlineData("", "11 dígitos")]
    [InlineData("2013131295", "11 dígitos")]
    [InlineData("201313129555", "11 dígitos")]
    [InlineData("2013a312955", "11 dígitos")]
    [InlineData("٢٠١٣١٣١٢٩٥٥", "11 dígitos")] // dígitos que no son 0-9
    [InlineData("20131312956", "no es válido")] // último dígito cambiado
    [InlineData("20131321955", "no es válido")] // dos dígitos invertidos
    public void Rechaza_los_mal_escritos_y_dice_por_que(string? texto, string mensaje) =>
        Assert.Contains(mensaje, Assert.Throws<ReglaIncumplidaException>(() => Ruc.Crear(texto)).Message);

    [Fact]
    public void Cada_numero_tiene_un_solo_digito_final_valido()
    {
        // Recorre los restos 10 y 11, que tienen regla propia.
        for (var i = 0; i < 50; i++) Assert.Single(Enumerable.Range(0, 10), d => EsValido($"{2055555500 + i}{d}"));
    }
}

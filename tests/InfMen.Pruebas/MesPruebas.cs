using InfMen.Dominio.Comun;

namespace InfMen.Pruebas;

public sealed class MesPruebas
{
    [Fact]
    public void Conoce_sus_dias_su_limite_y_el_mes_anterior()
    {
        var enero = Mes.Crear(" 2028-01 ");
        var febrero = Mes.De(new DateOnly(2028, 2, 17));

        Assert.Equal("2028-02", febrero.ToString());
        Assert.Equal((new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29)), (febrero.Primero, febrero.Ultimo));
        Assert.Equal(new DateOnly(2028, 3, 5), febrero.Limite);
        Assert.Equal(enero, febrero.Anterior);
        Assert.Equal("2027-12", enero.Anterior.ToString());
        Assert.Equal("2000-01", Mes.Crear("2000-01").ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2026-13")]
    [InlineData("2026-1")]
    [InlineData("11/2026")]
    [InlineData("2026-11-01")]
    [InlineData("0001-01")]
    public void Rechaza_lo_que_no_es_un_mes(string? texto) =>
        Assert.Contains("2026-11", Assert.Throws<ReglaIncumplidaException>(() => Mes.Crear(texto)).Message);
}

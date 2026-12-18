using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;

namespace InfMen.Pruebas;

public sealed class CorreoPruebas
{
    private static string DeLargo(int largo) => new string('a', largo - "@infmen.test".Length) + "@infmen.test";

    [Fact]
    public void Se_guarda_en_minusculas_y_sin_espacios() =>
        Assert.Equal("ana@infmen.test", Correo.Crear(" Ana@InfMen.Test ").Valor);

    [Fact]
    public void Acepta_hasta_el_largo_maximo()
    {
        Assert.True(Correo.TryCrear(DeLargo(254), out _));
        Assert.False(Correo.TryCrear(DeLargo(255), out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ana")]
    [InlineData("ana@")]
    [InlineData("Ana <ana@infmen.test>")]
    public void Rechaza_lo_que_no_es_un_correo(string? texto)
    {
        Assert.False(Correo.TryCrear(texto, out _));
        Assert.Contains($"«{texto}»", Assert.Throws<ReglaIncumplidaException>(() => Correo.Crear(texto)).Message);
    }
}

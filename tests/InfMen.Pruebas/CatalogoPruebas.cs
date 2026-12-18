using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Catalogo;
using InfMen.Dominio.Catalogo;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Pruebas;

public sealed class CatalogoPruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    private async Task<List<SeccionDto>> LeerCatalogo()
    {
        var cliente = await api.ClienteDe(ApiDePrueba.Admin.Correo);
        return (await cliente.GetFromJsonAsync<List<SeccionDto>>("/api/catalogo", Json.Opciones))!;
    }

    private async Task<List<IndicadorDto>> LeerIndicadores() =>
        [.. (await LeerCatalogo()).SelectMany(s => s.Indicadores)];

    [Fact]
    public async Task Sin_sesion_no_se_ve()
    {
        var respuesta = await api.CreateClient().GetAsync("/api/catalogo");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Trae_las_once_secciones_en_orden()
    {
        Assert.Equal(Enumerable.Range(0, 11), (await LeerCatalogo()).Select(s => s.Numero));
    }

    [Fact]
    public async Task Tiene_71_indicadores_41_por_medico_y_30_del_titular()
    {
        var indicadores = await LeerIndicadores();
        Assert.Equal(71, indicadores.Select(i => i.Codigo).Distinct().Count());
        Assert.Equal(41, indicadores.Count(i => i.Llena == QuienLlena.CadaMedico));
        Assert.Equal(30, indicadores.Count(i => i.Llena == QuienLlena.Titular));
    }

    [Fact]
    public async Task Solo_las_fotos_del_mes_usan_el_ultimo_valor_en_el_anio()
    {
        var fotos = (await LeerIndicadores()).Where(i => i.Anual == AcumuladoAnual.UltimoMes);
        Assert.Equal(["0.2", "3.1", "4.1", "4.2", "4.3", "4.4", "4.5", "4.6"], fotos.Select(i => i.Codigo));
    }

    [Fact]
    public async Task Solo_tres_indicadores_piden_detalle()
    {
        var conDetalle = (await LeerIndicadores()).Where(i => i.PideDetalle);
        Assert.Equal(["2.7.1", "5.10", "10.8"], conDetalle.Select(i => i.Codigo));
    }

    [Fact]
    public async Task Respeta_el_orden_de_la_lista_aunque_el_codigo_sea_5_10()
    {
        var capacitaciones = (await LeerCatalogo()).Single(s => s.Numero == 5).Indicadores;
        Assert.Equal(Enumerable.Range(1, 10).Select(n => $"5.{n}"), capacitaciones.Select(i => i.Codigo));
    }

    [Fact]
    public async Task Cada_indicador_explica_que_contar()
    {
        Assert.All(await LeerIndicadores(), i =>
        {
            Assert.NotEmpty(i.Nombre);
            Assert.NotEmpty(i.Unidad);
            Assert.True(i.QueContar.Length > 10, $"{i.Codigo}: «{i.QueContar}» no explica nada");
        });
    }

    [Fact]
    public async Task Cargar_otra_vez_no_duplica_ni_pisa_lo_corregido()
    {
        await using var propia = new ApiDePrueba();
        await propia.InitializeAsync();
        await propia.ConBase(db => db.Set<Indicador>().Where(i => i.Codigo == "4.6")
            .ExecuteUpdateAsync(c => c.SetProperty(i => i.Nombre, "Corregido por el médico")));
        await propia.ConBase(db => db.Set<Indicador>().Where(i => i.Codigo == "5.10").ExecuteDeleteAsync());

        await propia.CargarDatosIniciales();

        await propia.ConBase(async db =>
        {
            Assert.Equal(71, await db.Set<Indicador>().CountAsync());
            Assert.Equal("Corregido por el médico", (await db.Set<Indicador>().SingleAsync(i => i.Codigo == "4.6")).Nombre);
        });
    }
}

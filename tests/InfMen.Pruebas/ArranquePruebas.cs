using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Datos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InfMen.Pruebas;

public sealed class ArranquePruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    [Theory]
    [InlineData("", "Falta Sesion:Clave")]
    [InlineData("de-31-caracteres-es-muy-corta..", "al menos 32 caracteres")]
    public void Sin_una_clave_de_firma_segura_no_arranca_y_dice_por_que(string clave, string mensaje)
    {
        using var malConfigurada = api.WithWebHostBuilder(b => b.UseSetting("Sesion:Clave", clave));
        Assert.Contains(mensaje, Assert.Throws<OptionsValidationException>(() => malConfigurada.CreateClient()).Message);
    }

    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.Unauthorized)]
    public async Task La_documentacion_de_la_api_solo_se_publica_en_desarrollo(string entorno, HttpStatusCode esperado)
    {
        await using var app = api.WithWebHostBuilder(b => b.UseEnvironment(entorno));
        var cliente = app.CreateClient();

        Assert.Equal(esperado, (await cliente.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(esperado, (await cliente.GetAsync("/scalar/")).StatusCode);
    }

    [Fact]
    public async Task Los_rechazos_llegan_como_json()
    {
        var respuesta = await api.CreateClient().GetAsync("/api/catalogo");
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Un_error_interno_responde_500_sin_revelar_detalles()
    {
        await using var propia = new ApiDePrueba();
        await propia.InitializeAsync();
        var conSesion = await propia.ClienteDe(ApiDePrueba.Admin.Correo);
        await propia.ConBase(db => db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Usuarios\" RENAME TO \"Otra\""));

        await EsErrorSinDetalles(await propia.CreateClient().PostAsJsonAsync("/api/sesion", new { correo = "a@infmen.test", clave = "x" }));
        await EsErrorSinDetalles(await conSesion.GetAsync("/api/sesion"));
    }

    private static async Task EsErrorSinDetalles(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.InternalServerError, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("sqlite", await respuesta.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Las_migraciones_estan_al_dia_con_el_modelo()
    {
        using var db = new InfMenDb(new DbContextOptionsBuilder<InfMenDb>().UseNpgsql("Host=no-se-conecta").Options);
        Assert.False(db.Database.HasPendingModelChanges(), "Falta generar una migración.");
    }
}

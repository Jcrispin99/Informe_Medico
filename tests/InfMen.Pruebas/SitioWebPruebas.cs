using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace InfMen.Pruebas;

/// <summary>La API también entrega las pantallas: en el servidor hay un solo sitio.</summary>
public sealed class SitioWebPruebas : IClassFixture<ApiDePrueba>, IDisposable
{
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("infmen-web-");
    private readonly HttpClient _cliente;

    public SitioWebPruebas(ApiDePrueba api)
    {
        File.WriteAllText(Path.Combine(_carpeta.FullName, "index.html"), "<title>InfMen</title>");
        _carpeta.CreateSubdirectory("assets");
        File.WriteAllText(Path.Combine(_carpeta.FullName, "assets", "app-a1b2.js"), "1");
        _cliente = api.WithWebHostBuilder(b => b.UseWebRoot(_carpeta.FullName)).CreateClient();
    }

    public void Dispose() => _carpeta.Delete(recursive: true);

    [Fact]
    public async Task La_portada_se_ve_sin_sesion_y_siempre_se_pide_de_nuevo()
    {
        var respuesta = await _cliente.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("InfMen", await respuesta.Content.ReadAsStringAsync());
        Assert.Equal("no-cache", respuesta.Headers.CacheControl?.ToString());
        Assert.Contains("default-src 'self'", respuesta.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", respuesta.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Los_archivos_con_version_en_el_nombre_se_guardan_un_anio()
    {
        var respuesta = await _cliente.GetAsync("/assets/app-a1b2.js");
        Assert.Equal((TimeSpan.FromDays(365), true), (respuesta.Headers.CacheControl?.MaxAge, respuesta.Headers.CacheControl?.Extensions.Any(e => e.Name == "immutable")));
    }

    [Fact]
    public async Task Los_datos_siguen_pidiendo_sesion() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _cliente.GetAsync("/api/catalogo")).StatusCode);
}

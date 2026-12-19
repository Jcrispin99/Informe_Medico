using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace InfMen.Pruebas;

/// <summary>La API también entrega las pantallas: en el servidor hay un solo sitio.</summary>
public sealed class SitioWebPruebas : IClassFixture<ApiDePrueba>, IDisposable
{
    private readonly DirectoryInfo _carpeta = Directory.CreateTempSubdirectory("infmen-web-");
    private readonly WebApplicationFactory<Program> _sitio;
    private readonly HttpClient _cliente;

    public SitioWebPruebas(ApiDePrueba api)
    {
        File.WriteAllText(Path.Combine(_carpeta.FullName, "index.html"), "<title>InfMen</title>");
        _carpeta.CreateSubdirectory("assets");
        File.WriteAllText(Path.Combine(_carpeta.FullName, "assets", "app-a1b2.js"), "1");
        _sitio = api.WithWebHostBuilder(b => b.UseWebRoot(_carpeta.FullName));
        _cliente = _sitio.CreateClient();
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

    [Theory]
    [InlineData("/informes-medicos", HttpStatusCode.MovedPermanently, null)]
    [InlineData("/informes-medicos/", HttpStatusCode.OK, "no-cache")]
    [InlineData("/informes-medicos/assets/app-a1b2.js", HttpStatusCode.OK, "public, max-age=31536000, immutable")]
    [InlineData("/informes-medicos/api/catalogo", HttpStatusCode.Unauthorized, null)]
    public async Task Tambien_funciona_dentro_de_una_carpeta_de_otro_sitio(string direccion, HttpStatusCode estado, string? cache)
    {
        var cliente = _sitio.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<IStartupFilter, EnCarpeta>()))
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var respuesta = await cliente.GetAsync(direccion);

        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Equal(cache, respuesta.Headers.CacheControl?.ToString());
        if (estado == HttpStatusCode.MovedPermanently) Assert.EndsWith("/informes-medicos/", respuesta.Headers.Location?.ToString());
    }

    /// <summary>Hace lo mismo que un servidor web con una aplicación dentro de una carpeta: separa la carpeta del resto de la dirección.</summary>
    private sealed class EnCarpeta : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> siguiente) => app =>
        {
            app.UsePathBase("/informes-medicos");
            siguiente(app);
        };
    }
}

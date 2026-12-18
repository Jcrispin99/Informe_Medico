using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;

namespace InfMen.Pruebas;

/// <summary>La página /scalar se arma con este documento: si falla aquí, no se puede probar la API a mano.</summary>
public sealed class DocumentacionPruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    private HttpClient EnDesarrollo() => api.WithWebHostBuilder(b => b.UseEnvironment("Development")).CreateClient();

    private async Task<JsonNode> Documento() => (await EnDesarrollo().GetFromJsonAsync<JsonNode>("/openapi/v1.json"))!;

    [Fact]
    public async Task La_pagina_no_manda_nada_a_internet()
    {
        var pagina = await EnDesarrollo().GetStringAsync("/scalar/");

        Assert.Matches("\"telemetry\": ?false", pagina);
        Assert.Matches("\"showDeveloperTools\": ?\"never\"", pagina);
        Assert.Matches("\"withDefaultFonts\": ?false", pagina);
    }

    [Fact]
    public async Task Todo_pide_el_token_menos_entrar()
    {
        var documento = await Documento();

        Assert.Equal("bearer", (string?)documento["components"]!["securitySchemes"]!["Sesion"]!["scheme"]);
        Assert.NotNull(documento["security"]![0]!["Sesion"]);
        Assert.Empty(documento["paths"]!["/api/sesion"]!["post"]!["security"]!.AsArray());
        Assert.Null(documento["paths"]!["/api/empresas"]!["post"]!["security"]);
    }

    [Fact]
    public async Task Los_ejemplos_de_la_documentacion_funcionan_tal_cual()
    {
        var esquemas = (await Documento())["components"]!["schemas"]!;
        var admin = await api.ClienteDe(ApiDePrueba.Admin.Correo);
        Task<HttpResponseMessage> Probar(string ruta, string esquema) => admin.PostAsync(ruta, JsonContent.Create(esquemas[esquema]!["examples"]![0]));

        var medico = (int)(await (await Probar("/api/usuarios", "UsuarioNuevo")).Leer<JsonNode>())["id"]!;
        Assert.Equal(2, medico);
        var empresa = $"/api/empresas/{(await (await Probar("/api/empresas", "EmpresaDatos")).Leer<JsonNode>())["id"]}";
        await (await Probar($"{empresa}/medicos", "AsignacionDatos")).Leer<JsonNode>();
        await (await Probar($"{empresa}/ordenes", "OrdenDatos")).Leer<JsonNode>();
    }
}

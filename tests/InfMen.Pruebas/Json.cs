using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;

namespace InfMen.Pruebas;

internal static class Json
{
    public static async Task<T> Leer<T>(this HttpResponseMessage respuesta)
    {
        Assert.True(respuesta.IsSuccessStatusCode, $"{(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
        return (await respuesta.Content.ReadFromJsonAsync<T>(Opciones))!;
    }

    public static async Task Rechaza(this Task<HttpResponseMessage> pedido, HttpStatusCode estado, string mensaje = "")
    {
        var respuesta = await pedido;
        Assert.Equal(estado, respuesta.StatusCode);
        Assert.Contains(mensaje, (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    // Sin números: la API debe mandar «Medico», no 0.
    public static readonly JsonSerializerOptions Opciones =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };
}

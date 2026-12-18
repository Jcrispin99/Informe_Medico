using System.Text.Json;
using System.Text.Json.Serialization;

namespace InfMen.Pruebas;

internal static class Json
{
    // Sin números: la API debe mandar «Medico», no 0.
    public static readonly JsonSerializerOptions Opciones =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };
}

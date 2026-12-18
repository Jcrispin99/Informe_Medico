using System.Text.Json;
using System.Text.Json.Serialization;

namespace InfMen.Pruebas;

internal static class Json
{
    public static readonly JsonSerializerOptions Opciones =
        new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}

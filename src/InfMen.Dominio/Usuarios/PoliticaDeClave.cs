using InfMen.Dominio.Comun;

namespace InfMen.Dominio.Usuarios;

public static class PoliticaDeClave
{
    public const int LargoMinimo = 12;

    public static string Exigir(string? clave) =>
        clave?.Length >= LargoMinimo
            ? clave
            : throw new ReglaIncumplidaException($"La clave debe tener al menos {LargoMinimo} caracteres.");
}

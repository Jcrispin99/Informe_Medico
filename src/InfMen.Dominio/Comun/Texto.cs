namespace InfMen.Dominio.Comun;

public static class Texto
{
    public static string Obligatorio(string? valor, string campo, int maximo) =>
        Opcional(valor, campo, maximo) ?? throw new ReglaIncumplidaException($"Falta {campo}.");

    /// <summary>Sin espacios alrededor; lo que está en blanco se guarda como vacío.</summary>
    public static string? Opcional(string? valor, string campo, int maximo)
    {
        var limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio)) return null;
        return limpio.Length <= maximo
            ? limpio
            : throw new ReglaIncumplidaException($"Es demasiado largo: {campo} admite hasta {maximo} caracteres.");
    }
}

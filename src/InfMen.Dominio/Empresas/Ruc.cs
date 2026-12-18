using InfMen.Dominio.Comun;

namespace InfMen.Dominio.Empresas;

/// <summary>RUC peruano: 11 dígitos, donde el último se calcula con los otros diez. Así se detectan errores al escribirlo.</summary>
public sealed record Ruc
{
    public const int Largo = 11;
    private static readonly int[] Pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

    private Ruc(string valor) => Valor = valor;

    public string Valor { get; }

    public static Ruc Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? "";
        if (!SonOnceDigitos(limpio)) throw new ReglaIncumplidaException("El RUC debe tener 11 dígitos.");
        if (limpio[^1] - '0' != DigitoFinal(limpio)) throw new ReglaIncumplidaException("El RUC no es válido: revisa que los dígitos estén bien escritos.");
        return new Ruc(limpio);
    }

    private static bool SonOnceDigitos(string texto) => texto.Length == Largo && texto.All(char.IsAsciiDigit);

    private static int DigitoFinal(string digitos) =>
        (11 - Pesos.Select((peso, i) => peso * (digitos[i] - '0')).Sum() % 11) % 10;
}

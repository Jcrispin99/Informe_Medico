using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;
using InfMen.Dominio.Comun;

namespace InfMen.Dominio.Usuarios;

/// <summary>Un correo válido, siempre en minúsculas y sin espacios alrededor.</summary>
public sealed record Correo
{
    public const int LargoMaximo = 254;

    private Correo(string valor) => Valor = valor;

    public string Valor { get; }

    public static bool TryCrear(string? texto, [NotNullWhen(true)] out Correo? correo)
    {
        correo = texto is null ? null : DesdeLimpio(texto.Trim().ToLowerInvariant());
        return correo is not null;
    }

    public static Correo Crear(string? texto) =>
        TryCrear(texto, out var correo) ? correo : throw new ReglaIncumplidaException($"«{texto}» no es un correo válido.");

    // MailAddress también acepta «Ana <ana@x.pe>»; aquí solo vale la dirección sola.
    private static Correo? DesdeLimpio(string limpio) =>
        limpio.Length <= LargoMaximo && MailAddress.TryCreate(limpio, out var direccion) && direccion.Address == limpio
            ? new Correo(limpio)
            : null;
}

using Microsoft.AspNetCore.Identity;

namespace InfMen.Api.Sesion;

public sealed class CifradorDeClaves
{
    // PasswordHasher pide un usuario, pero no lo usa.
    private static readonly object Nadie = new();
    private readonly PasswordHasher<object> _cifrador = new();
    private readonly string _senuelo;

    public CifradorDeClaves() => _senuelo = Cifrar(Guid.NewGuid().ToString());

    public string Cifrar(string clave) => _cifrador.HashPassword(Nadie, clave);

    /// <summary>
    /// Si no hay clave guardada compara contra un señuelo, para que responder tarde lo mismo
    /// y no delate qué correos existen.
    /// </summary>
    public bool Coincide(string? cifrada, string? clave) =>
        _cifrador.VerifyHashedPassword(Nadie, cifrada ?? _senuelo, clave ?? "") != PasswordVerificationResult.Failed;
}

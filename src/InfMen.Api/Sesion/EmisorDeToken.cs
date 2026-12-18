using InfMen.Dominio.Usuarios;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace InfMen.Api.Sesion;

public sealed class EmisorDeToken(IOptions<SesionOpciones> opciones, TimeProvider reloj)
{
    public (string Token, DateTimeOffset Vence) Emitir(Usuario usuario)
    {
        var ahora = reloj.GetUtcNow();
        var vence = ahora.AddHours(opciones.Value.Horas);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = SesionOpciones.Emisor,
            Audience = SesionOpciones.Emisor,
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = vence.UtcDateTime,
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = usuario.Id.ToString() },
            SigningCredentials = new SigningCredentials(opciones.Value.CrearClaveDeFirma(), SecurityAlgorithms.HmacSha256)
        });
        return (token, vence);
    }
}

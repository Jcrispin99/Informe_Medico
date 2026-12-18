using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace InfMen.Api.Comun;

public static class Permisos
{
    public const string SoloAdministrador = nameof(SoloAdministrador);

    public static int Id(this ClaimsPrincipal yo) => int.Parse(yo.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

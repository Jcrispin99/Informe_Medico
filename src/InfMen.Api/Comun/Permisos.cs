using System.Security.Claims;
using InfMen.Dominio.Usuarios;
using Microsoft.IdentityModel.JsonWebTokens;

namespace InfMen.Api.Comun;

public static class Permisos
{
    public const string SoloAdministrador = nameof(SoloAdministrador);

    /// <summary>Ver todas las empresas, cargarlas y decidir sobre sus reportes. El administrador puede todo lo que puede el supervisor.</summary>
    public const string Supervisar = nameof(Supervisar);

    public static readonly string[] RolesQueSupervisan = [nameof(Rol.Supervisor), nameof(Rol.Administrador)];

    public static int Id(this ClaimsPrincipal yo) => int.Parse(yo.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    public static bool Administra(this ClaimsPrincipal yo) => yo.IsInRole(nameof(Rol.Administrador));

    public static bool Supervisa(this ClaimsPrincipal yo) => RolesQueSupervisan.Any(yo.IsInRole);
}

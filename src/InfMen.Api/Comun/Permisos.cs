using System.Security.Claims;
using InfMen.Dominio.Usuarios;
using Microsoft.IdentityModel.JsonWebTokens;

namespace InfMen.Api.Comun;

public static class Permisos
{
    public const string SoloAdministrador = nameof(SoloAdministrador);
    public const string SoloSupervisor = nameof(SoloSupervisor);

    /// <summary>Crear y corregir empresas, asignarles médicos y registrar sus órdenes.</summary>
    public const string CargarEmpresas = nameof(CargarEmpresas);

    /// <summary>El supervisor y el administrador ven todas las empresas.</summary>
    public const string VerTodo = nameof(VerTodo);

    public static readonly string[] RolesQueVenTodo = [nameof(Rol.Supervisor), nameof(Rol.Administrador)];

    public static int Id(this ClaimsPrincipal yo) => int.Parse(yo.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    public static bool VeTodo(this ClaimsPrincipal yo) => RolesQueVenTodo.Any(yo.IsInRole);
}

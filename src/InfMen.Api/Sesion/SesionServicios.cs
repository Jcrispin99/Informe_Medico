using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Usuarios;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace InfMen.Api.Sesion;

public static class SesionServicios
{
    public static void AddSesion(this IServiceCollection servicios)
    {
        servicios.AddOptions<SesionOpciones>().BindConfiguration(SesionOpciones.Seccion).ValidateDataAnnotations().ValidateOnStart();
        servicios.AddSingleton(TimeProvider.System);
        servicios.AddSingleton<CifradorDeClaves>();
        servicios.AddSingleton<EmisorDeToken>();

        servicios.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        servicios.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<SesionOpciones>>((jwt, sesion) =>
            {
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = SesionOpciones.Emisor,
                    ValidAudience = SesionOpciones.Emisor,
                    IssuerSigningKey = sesion.Value.CrearClaveDeFirma(),
                    NameClaimType = ClaimTypes.Name,
                    RoleClaimType = ClaimTypes.Role
                };
                jwt.Events = new JwtBearerEvents { OnTokenValidated = CargarUsuarioAsync };
            });

        // Todo pide sesión, salvo lo que diga AllowAnonymous.
        servicios.AddAuthorizationBuilder()
            .AddPolicy(Permisos.SoloAdministrador, p => p.RequireRole(nameof(Rol.Administrador)))
            .AddPolicy(Permisos.SoloSupervisor, p => p.RequireRole(nameof(Rol.Supervisor)))
            .AddPolicy(Permisos.CargarEmpresas, p => p.RequireRole(nameof(Rol.Supervisor), nameof(Rol.Administrador)))
            .AddPolicy(Permisos.VerTodo, p => p.RequireRole(Permisos.RolesQueVenTodo))
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }

    /// <summary>
    /// El token solo dice quién es. El nombre, el rol y si sigue activo se leen de la base en cada pedido,
    /// para que desactivar a alguien o cambiarle el rol valga de inmediato.
    /// </summary>
    private static async Task CargarUsuarioAsync(TokenValidatedContext contexto)
    {
        var db = contexto.HttpContext.RequestServices.GetRequiredService<InfMenDb>();
        var id = contexto.Principal!.Id();
        var usuario = await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.Activo, contexto.HttpContext.RequestAborted);
        if (usuario is null)
        {
            contexto.Fail("El usuario no existe o está desactivado.");
            return;
        }

        ((ClaimsIdentity)contexto.Principal!.Identity!).AddClaims(
        [
            new Claim(ClaimTypes.Name, usuario.Nombre),
            new Claim(ClaimTypes.Email, usuario.Correo.Valor),
            new Claim(ClaimTypes.Role, usuario.Rol.ToString())
        ]);
    }
}

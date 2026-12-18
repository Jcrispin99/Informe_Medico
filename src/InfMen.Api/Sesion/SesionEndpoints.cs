using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Sesion;

public sealed record Credenciales(string? Correo, string? Clave);

public sealed record UsuarioDto(string Nombre, string Correo, Rol Rol);

public sealed record CambioDeClave(string? Actual, string? Nueva);

public sealed record SesionIniciada(string Token, DateTimeOffset Vence, UsuarioDto Usuario);

public static class SesionEndpoints
{
    public static void MapSesion(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup("/api/sesion").WithTags("Sesión");
        grupo.MapPost("", IniciarAsync).AllowAnonymous().WithSummary("Entrar con correo y clave");
        grupo.MapGet("", (ClaimsPrincipal yo) => new UsuarioDto(
                yo.FindFirstValue(ClaimTypes.Name)!, yo.FindFirstValue(ClaimTypes.Email)!, Enum.Parse<Rol>(yo.FindFirstValue(ClaimTypes.Role)!)))
            .WithSummary("Quién soy");
        grupo.MapPut("clave", CambiarClaveAsync).WithSummary("Cambiar mi clave");
    }

    private static async Task<NoContent> CambiarClaveAsync(
        CambioDeClave cambio, ClaimsPrincipal yo, InfMenDb db, CifradorDeClaves cifrador, CancellationToken cancelacion)
    {
        var usuario = await db.Usuarios.SingleAsync(u => u.Id == yo.Id(), cancelacion);
        if (!cifrador.Coincide(usuario.ClaveCifrada, cambio.Actual)) throw new ReglaIncumplidaException("La clave actual no es correcta.");

        usuario.CambiarClave(cifrador.Cifrar(PoliticaDeClave.Exigir(cambio.Nueva)));
        await db.SaveChangesAsync(cancelacion);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<SesionIniciada>, ProblemHttpResult>> IniciarAsync(
        Credenciales credenciales, InfMenDb db, CifradorDeClaves cifrador, EmisorDeToken emisor, CancellationToken cancelacion)
    {
        var usuario = await BuscarActivoAsync(db, credenciales.Correo, cancelacion);
        var claveCorrecta = cifrador.Coincide(usuario?.ClaveCifrada, credenciales.Clave);
        if (usuario is null || !claveCorrecta)
            return TypedResults.Problem(title: "Correo o clave incorrectos.", statusCode: StatusCodes.Status401Unauthorized);

        var (token, vence) = emisor.Emitir(usuario);
        return TypedResults.Ok(new SesionIniciada(token, vence, new UsuarioDto(usuario.Nombre, usuario.Correo.Valor, usuario.Rol)));
    }

    private static async Task<Usuario?> BuscarActivoAsync(InfMenDb db, string? texto, CancellationToken cancelacion) =>
        Correo.TryCrear(texto, out var correo)
            ? await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Correo == correo && u.Activo, cancelacion)
            : null;
}

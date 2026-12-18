using System.Linq.Expressions;
using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Api.Empresas;
using InfMen.Api.Sesion;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Usuarios;

public sealed record UsuarioNuevo(string? Nombre, string? Correo, Rol? Rol, string? Colegiatura, string? Clave);

/// <summary>Sin rol: por aquí solo se crean médicos.</summary>
public sealed record MedicoNuevo(string? Nombre, string? Correo, string? Colegiatura, string? Clave);

public sealed record UsuarioCambios(string? Nombre, string? Correo, string? Colegiatura, bool Activo);

public sealed record ClaveNueva(string? Clave);

public sealed record UsuarioDetalle(int Id, string Nombre, string Correo, Rol Rol, string? Colegiatura, bool Activo);

public static class UsuarioEndpoints
{
    private static readonly Expression<Func<Usuario, UsuarioDetalle>> ADetalle =
        u => new UsuarioDetalle(u.Id, u.Nombre, u.Correo.Valor, u.Rol, u.Colegiatura, u.Activo);

    private static readonly Func<Usuario, UsuarioDetalle> Detallar = ADetalle.Compile();

    public static void MapUsuarios(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup("/api/usuarios").WithTags("Usuarios").RequireAuthorization(Permisos.SoloAdministrador);
        grupo.MapGet("", (InfMenDb db, CancellationToken cancelacion) =>
            db.Usuarios.OrderBy(u => u.Nombre).Select(ADetalle).ToListAsync(cancelacion)).WithSummary("Todos los usuarios");
        grupo.MapPost("", async (UsuarioNuevo datos, InfMenDb db, CifradorDeClaves cifrador, CancellationToken cancelacion) =>
                TypedResults.Created((string?)null, Detallar(await CrearAsync(datos, db, cifrador, cancelacion))))
            .WithSummary("Crear un usuario");
        grupo.MapPut("{id:int}", CorregirAsync).WithSummary("Corregir o desactivar un usuario");
        grupo.MapPut("{id:int}/clave", ReponerClaveAsync).WithSummary("Poner una clave nueva a quien la olvidó");

        var medicos = rutas.MapGroup("/api/medicos").WithTags("Médicos").RequireAuthorization(Permisos.Supervisar);
        medicos.MapGet("", (InfMenDb db, CancellationToken cancelacion) =>
                db.Usuarios.Where(u => u.Rol == Rol.Medico && u.Activo).OrderBy(u => u.Nombre)
                    .Select(u => new MedicoDto(u.Id, u.Nombre, u.Activo)).ToListAsync(cancelacion))
            .WithSummary("Médicos que se pueden asignar");
        medicos.MapPost("", async (MedicoNuevo datos, InfMenDb db, CifradorDeClaves cifrador, CancellationToken cancelacion) =>
            {
                var nuevo = await CrearAsync(new UsuarioNuevo(datos.Nombre, datos.Correo, Rol.Medico, datos.Colegiatura, datos.Clave), db, cifrador, cancelacion);
                return TypedResults.Created((string?)null, new MedicoDto(nuevo.Id, nuevo.Nombre, nuevo.Activo));
            })
            .WithSummary("Crear la cuenta de un médico");
    }

    private static async Task<Usuario> CrearAsync(
        UsuarioNuevo datos, InfMenDb db, CifradorDeClaves cifrador, CancellationToken cancelacion)
    {
        var usuario = new Usuario(
            datos.Nombre, Correo.Crear(datos.Correo), datos.Rol ?? throw new ReglaIncumplidaException("Falta el rol."),
            cifrador.Cifrar(PoliticaDeClave.Exigir(datos.Clave)), datos.Colegiatura);
        await ExigirCorreoLibreAsync(db, usuario.Correo, usuario.Id, cancelacion);
        db.Add(usuario);
        await db.SaveChangesAsync(cancelacion);
        return usuario;
    }

    private static async Task<Results<Ok<UsuarioDetalle>, NotFound>> CorregirAsync(
        int id, UsuarioCambios cambios, ClaimsPrincipal yo, InfMenDb db, CancellationToken cancelacion)
    {
        if (id == yo.Id() && !cambios.Activo) throw new ReglaIncumplidaException("No puedes desactivar tu propia cuenta.");
        var correo = Correo.Crear(cambios.Correo);
        await ExigirCorreoLibreAsync(db, correo, id, cancelacion);

        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, cancelacion);
        if (usuario is null) return TypedResults.NotFound();

        usuario.Corregir(cambios.Nombre, correo, cambios.Colegiatura, cambios.Activo);
        await db.SaveChangesAsync(cancelacion);
        return TypedResults.Ok(Detallar(usuario));
    }

    private static async Task<Results<NoContent, NotFound>> ReponerClaveAsync(
        int id, ClaveNueva datos, InfMenDb db, CifradorDeClaves cifrador, CancellationToken cancelacion)
    {
        var clave = cifrador.Cifrar(PoliticaDeClave.Exigir(datos.Clave));
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == id, cancelacion);
        if (usuario is null) return TypedResults.NotFound();

        usuario.CambiarClave(clave);
        await db.SaveChangesAsync(cancelacion);
        return TypedResults.NoContent();
    }

    private static async Task ExigirCorreoLibreAsync(InfMenDb db, Correo correo, int id, CancellationToken cancelacion)
    {
        if (await db.Usuarios.AnyAsync(u => u.Correo == correo && u.Id != id, cancelacion))
            throw new DuplicadoException($"Ya hay otro usuario con el correo {correo.Valor}.");
    }
}

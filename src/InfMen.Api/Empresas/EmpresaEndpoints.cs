using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Usuarios;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Empresas;

public static class EmpresaEndpoints
{
    public static void MapEmpresas(this IEndpointRouteBuilder rutas)
    {
        var ver = rutas.MapGroup("/api/empresas").WithTags("Empresas");
        ver.MapGet("", ListarAsync).WithSummary("Empresas que puedo ver");
        ver.MapGet("{id:int}", VerAsync).WithSummary("Una empresa, con sus órdenes y médicos");
        ver.MapGet("{id:int}/logo", VerLogoAsync).WithSummary("La imagen del logo");

        var cambiar = rutas.MapGroup("/api/empresas").WithTags("Empresas").RequireAuthorization(Permisos.CargarEmpresas);
        cambiar.MapPost("", CrearAsync).WithSummary("Crear una empresa");
        cambiar.MapPut("{id:int}", CorregirAsync).WithSummary("Corregir o desactivar una empresa");
        // Sin token antifalsificación: la sesión va en una cabecera, no en una cookie.
        cambiar.MapPut("{id:int}/logo", PonerLogoAsync).DisableAntiforgery().WithSummary("Subir o reemplazar el logo (PNG o JPG, hasta 1 MB)");

        rutas.MapGet("/api/medicos", (InfMenDb db, CancellationToken cancelacion) =>
                db.Usuarios.Where(u => u.Rol == Rol.Medico && u.Activo).OrderBy(u => u.Nombre)
                    .Select(u => new MedicoDto(u.Id, u.Nombre, u.Activo)).ToListAsync(cancelacion))
            .WithTags("Médicos de la empresa").RequireAuthorization(Permisos.CargarEmpresas).WithSummary("Médicos que se pueden asignar");

        var medicos = rutas.MapGroup("/api/empresas/{id:int}/medicos").WithTags("Médicos de la empresa").RequireAuthorization(Permisos.CargarEmpresas);
        medicos.MapPost("", AsignarAsync).WithSummary("Asignar un médico");
        medicos.MapPut("{asignacionId:int}", (int id, int asignacionId, AsignacionDatos datos, InfMenDb db, CancellationToken cancelacion) =>
                CambiarAsync(db, id, e => e.CambiarAsignacion(asignacionId, datos.Periodo()), cancelacion))
            .WithSummary("Cambiar las fechas de una asignación");
        medicos.MapDelete("{asignacionId:int}", (int id, int asignacionId, InfMenDb db, CancellationToken cancelacion) =>
                CambiarAsync(db, id, e => e.QuitarAsignacion(asignacionId), cancelacion))
            .WithSummary("Quitar una asignación hecha por error");

        var ordenes = rutas.MapGroup("/api/empresas/{id:int}/ordenes").WithTags("Órdenes de servicio").RequireAuthorization(Permisos.CargarEmpresas);
        ordenes.MapPost("", (int id, OrdenDatos datos, InfMenDb db, CancellationToken cancelacion) =>
                CambiarAsync(db, id, e => { e.AgregarOrden(datos.Numero, datos.Periodo(), datos.TitularId ?? 0); return true; }, cancelacion))
            .WithSummary("Agregar una orden");
        ordenes.MapPut("{ordenId:int}", (int id, int ordenId, OrdenDatos datos, InfMenDb db, CancellationToken cancelacion) =>
                CambiarAsync(db, id, e => e.CambiarOrden(ordenId, datos.Numero, datos.Periodo(), datos.TitularId ?? 0), cancelacion))
            .WithSummary("Corregir, cerrar o cambiar de titular una orden");
    }

    private static Task<List<EmpresaResumen>> ListarAsync(ClaimsPrincipal yo, InfMenDb db, Calendario calendario, CancellationToken cancelacion) =>
        db.Empresas.VisiblesPara(yo, calendario.Hoy).ResumirAsync(calendario.Hoy, cancelacion);

    private static async Task<Results<Ok<EmpresaDetalle>, NotFound>> VerAsync(
        int id, ClaimsPrincipal yo, InfMenDb db, Calendario calendario, CancellationToken cancelacion) =>
        await db.Empresas.VisiblesPara(yo, calendario.Hoy).DetallarAsync(id, cancelacion) is { } empresa
            ? TypedResults.Ok(empresa)
            : TypedResults.NotFound();

    private static async Task<Results<FileContentHttpResult, NotFound>> VerLogoAsync(
        int id, ClaimsPrincipal yo, InfMenDb db, Calendario calendario, CancellationToken cancelacion)
    {
        var logo = await db.Empresas.VisiblesPara(yo, calendario.Hoy).AsNoTracking()
            .Where(e => e.Id == id).Select(e => e.Logo).SingleOrDefaultAsync(cancelacion);
        return logo is null ? TypedResults.NotFound() : TypedResults.File(logo.Contenido, logo.Tipo);
    }

    private static async Task<Created<EmpresaDetalle>> CrearAsync(EmpresaDatos datos, InfMenDb db, CancellationToken cancelacion)
    {
        var empresa = new Empresa(datos.Leer());
        await ExigirRucLibreAsync(db, empresa.Ruc, empresa.Id, cancelacion);
        db.Add(empresa);
        await db.SaveChangesAsync(cancelacion);
        return TypedResults.Created($"/api/empresas/{empresa.Id}", await db.Empresas.DetallarAsync(empresa.Id, cancelacion));
    }

    private static async Task<Results<Ok<EmpresaDetalle>, NotFound>> CorregirAsync(
        int id, EmpresaDatos datos, InfMenDb db, CancellationToken cancelacion)
    {
        var nuevos = datos.Leer();
        await ExigirRucLibreAsync(db, nuevos.Ruc, id, cancelacion);
        return await CambiarAsync(db, id, e => { e.Corregir(nuevos, datos.Activa ?? e.Activa); return true; }, cancelacion);
    }

    private static async Task<Results<NoContent, NotFound>> PonerLogoAsync(int id, IFormFile archivo, InfMenDb db, CancellationToken cancelacion)
    {
        var empresa = await db.Empresas.Include(e => e.Logo).SingleOrDefaultAsync(e => e.Id == id, cancelacion);
        if (empresa is null) return TypedResults.NotFound();

        using var contenido = new MemoryStream();
        await archivo.CopyToAsync(contenido, cancelacion);
        empresa.PonerLogo(contenido.ToArray());
        await db.SaveChangesAsync(cancelacion);
        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<EmpresaDetalle>, NotFound>> AsignarAsync(
        int id, AsignacionDatos datos, InfMenDb db, CancellationToken cancelacion)
    {
        var medico = await db.Usuarios.SingleOrDefaultAsync(u => u.Id == datos.MedicoId, cancelacion);
        return await CambiarAsync(db, id, e => { e.Asignar(medico, datos.Periodo()); return true; }, cancelacion);
    }

    /// <summary>Carga la empresa completa, aplica el cambio y la devuelve como quedó.</summary>
    private static async Task<Results<Ok<EmpresaDetalle>, NotFound>> CambiarAsync(
        InfMenDb db, int id, Func<Empresa, bool> cambio, CancellationToken cancelacion)
    {
        var empresa = await db.Empresas.Include(e => e.Ordenes).Include(e => e.Asignaciones).AsSplitQuery()
            .SingleOrDefaultAsync(e => e.Id == id, cancelacion);
        if (empresa is null || !cambio(empresa)) return TypedResults.NotFound();

        await db.SaveChangesAsync(cancelacion);
        return TypedResults.Ok(await db.Empresas.DetallarAsync(id, cancelacion));
    }

    private static async Task ExigirRucLibreAsync(InfMenDb db, Ruc ruc, int id, CancellationToken cancelacion)
    {
        if (await db.Empresas.AnyAsync(e => e.Ruc == ruc && e.Id != id, cancelacion))
            throw new DuplicadoException($"Ya hay otra empresa con el RUC {ruc.Valor}.");
    }
}

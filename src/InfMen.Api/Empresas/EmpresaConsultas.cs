using System.Linq.Expressions;
using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Empresas;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Empresas;

public static class EmpresaConsultas
{
    /// <summary>Las empresas que puede ver esta persona. El médico, solo las que tiene asignadas hoy.</summary>
    public static IQueryable<Empresa> VisiblesPara(this DbSet<Empresa> empresas, ClaimsPrincipal yo, DateOnly hoy)
    {
        if (yo.Supervisa()) return empresas;

        var mia = DeHoy(yo.Id(), hoy);
        return empresas.Where(e => e.Asignaciones.AsQueryable().Any(mia));
    }

    /// <summary>Las asignaciones de un médico que valen hoy.</summary>
    public static Expression<Func<Asignacion, bool>> DeHoy(int medicoId, DateOnly hoy) =>
        a => a.MedicoId == medicoId && (a.Desde == null || a.Desde <= hoy) && (a.Hasta == null || a.Hasta >= hoy);

    public static Task<List<EmpresaResumen>> ResumirAsync(this IQueryable<Empresa> empresas, DateOnly hoy, CancellationToken cancelacion) =>
        empresas
            .OrderBy(e => e.RazonSocial)
            .Select(e => new EmpresaResumen(
                e.Id, e.Ruc.Valor, e.RazonSocial, e.NombreComercial, e.Activa, e.Logo != null,
                e.Ordenes
                    .Where(o => o.FechaContratacion <= hoy && (o.FechaFin == null || o.FechaFin >= hoy))
                    .OrderBy(o => o.Numero)
                    .Select(o => new OrdenVigenteDto(o.Numero, o.Titular == null ? null : o.Titular.Nombre))
                    .ToList()))
            .ToListAsync(cancelacion);

    public static Task<EmpresaDetalle?> DetallarAsync(this IQueryable<Empresa> empresas, int id, CancellationToken cancelacion) =>
        empresas
            .Where(e => e.Id == id)
            .Select(e => new EmpresaDetalle(
                e.Id, e.Ruc.Valor, e.RazonSocial, e.NombreComercial, e.Direccion, e.Correo == null ? null : e.Correo.Valor,
                e.Telefono, e.Contacto, e.Activa, e.Logo != null,
                e.Ordenes
                    .OrderByDescending(o => o.FechaContratacion)
                    .Select(o => new OrdenDto(
                        o.Id, o.Numero, o.FechaContratacion, o.FechaFin, o.Titular == null ? null : new MedicoDto(o.Titular.Id, o.Titular.Nombre, o.Titular.Activo)))
                    .ToList(),
                e.Asignaciones
                    .OrderBy(a => a.Medico.Nombre).ThenBy(a => a.Desde)
                    .Select(a => new AsignacionDto(a.Id, new MedicoDto(a.MedicoId, a.Medico.Nombre, a.Medico.Activo), a.Desde, a.Hasta, a.Ordenes.Select(o => o.Id).ToList()))
                    .ToList()))
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancelacion);
}

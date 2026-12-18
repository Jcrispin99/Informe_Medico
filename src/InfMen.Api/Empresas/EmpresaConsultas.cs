using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Empresas;

public static class EmpresaConsultas
{
    /// <summary>Las empresas que puede ver esta persona. El médico, solo las que tiene asignadas hoy.</summary>
    public static IQueryable<Empresa> VisiblesPara(this DbSet<Empresa> empresas, ClaimsPrincipal yo, DateOnly hoy)
    {
        if (yo.IsInRole(nameof(Rol.Administrador)) || yo.IsInRole(nameof(Rol.Supervisor))) return empresas;

        var id = yo.Id();
        return empresas.Where(e => e.Asignaciones.Any(a => a.MedicoId == id && a.Desde <= hoy && (a.Hasta == null || a.Hasta >= hoy)));
    }

    public static Task<List<EmpresaResumen>> ResumirAsync(this IQueryable<Empresa> empresas, DateOnly hoy, CancellationToken cancelacion) =>
        empresas
            .OrderBy(e => e.RazonSocial)
            .Select(e => new EmpresaResumen(
                e.Id, e.Ruc.Valor, e.RazonSocial, e.NombreComercial, e.Activa, e.Logo != null,
                e.Ordenes
                    .Where(o => o.FechaContratacion <= hoy && (o.FechaFin == null || o.FechaFin >= hoy))
                    .Select(o => new OrdenVigenteDto(o.Numero, o.Titular.Nombre))
                    .FirstOrDefault()))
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
                        o.Id, o.Numero, o.FechaContratacion, o.FechaFin, new MedicoDto(o.TitularId, o.Titular.Nombre, o.Titular.Activo)))
                    .ToList(),
                e.Asignaciones
                    .OrderBy(a => a.Medico.Nombre).ThenBy(a => a.Desde)
                    .Select(a => new AsignacionDto(a.Id, new MedicoDto(a.MedicoId, a.Medico.Nombre, a.Medico.Activo), a.Desde, a.Hasta))
                    .ToList()))
            .AsSplitQuery()
            .SingleOrDefaultAsync(cancelacion);
}

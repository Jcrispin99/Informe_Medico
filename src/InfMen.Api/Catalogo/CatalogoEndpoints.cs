using InfMen.Api.Datos;
using InfMen.Dominio.Catalogo;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Catalogo;

public sealed record SeccionDto(int Numero, string Nombre, string Fuente, IReadOnlyList<IndicadorDto> Indicadores);

public sealed record IndicadorDto(
    int Id, string Codigo, string? Subgrupo, string Nombre, string Unidad,
    QuienLlena Llena, AcumuladoAnual Anual, bool PideDetalle, string QueContar);

public static class CatalogoEndpoints
{
    public static void MapCatalogo(this IEndpointRouteBuilder rutas) =>
        rutas.MapGet("/api/catalogo", LeerAsync).WithTags("Catálogo").WithSummary("Secciones e indicadores, en el orden de la lista");

    private static Task<List<SeccionDto>> LeerAsync(InfMenDb db, CancellationToken cancelacion) =>
        db.Secciones
            .OrderBy(s => s.Numero)
            .Select(s => new SeccionDto(s.Numero, s.Nombre, s.Fuente, s.Indicadores
                .OrderBy(i => i.Orden)
                .Select(i => new IndicadorDto(
                    i.Id, i.Codigo, i.Subgrupo, i.Nombre, i.Unidad, i.Llena, i.Anual, i.PideDetalle, i.QueContar))
                .ToList()))
            .ToListAsync(cancelacion);
}

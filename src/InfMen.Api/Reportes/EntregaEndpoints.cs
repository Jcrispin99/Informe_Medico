using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Reportes;

/// <summary>Lo que llena cada médico. Cada quien llega solo a lo suyo, menos el administrador, que puede llenar por otro.</summary>
public static class EntregaEndpoints
{
    /// <summary>Una entrega con todo lo necesario para revisarla: su reporte, el catálogo y el mes anterior.</summary>
    private sealed record Hoja(Reporte Reporte, Entrega Entrega, CatalogoVigente Catalogo, Consolidado? Anterior);

    public static void MapEntregas(this IEndpointRouteBuilder rutas)
    {
        var mias = rutas.MapGroup("/api/entregas").WithTags("Llenar el mes");
        mias.MapGet("", ListarAsync).WithSummary("Mis entregas de un mes. Sin mes, todo lo que me falta enviar");
        mias.MapGet("{id:int}", ([AsParameters] Pedido pedido) => CambiarAsync(pedido, (_, _) => { }))
            .WithSummary("Una entrega, con el valor del mes anterior y los avisos");
        mias.MapPut("{id:int}/valores", (ValoresDatos datos, [AsParameters] Pedido pedido) =>
                CambiarAsync(pedido, (hoja, autor) => hoja.Reporte.Guardar(hoja.Entrega, datos.Leer(), hoja.Catalogo, autor)))
            .WithSummary("Guardar los valores que cambiaron. Sin cantidad, el campo queda vacío");
        mias.MapPost("{id:int}/sin-actividad", (SinActividadDatos datos, [AsParameters] Pedido pedido) =>
                CambiarAsync(pedido, (hoja, autor) => hoja.Reporte.SinActividad(hoja.Entrega, datos.Seccion, hoja.Catalogo, autor)))
            .WithSummary("Poner 0 en lo que está vacío, en una sección o en todas");
        mias.MapPost("{id:int}/enviar", (EnviarDatos datos, [AsParameters] Pedido pedido) =>
                CambiarAsync(pedido, (hoja, autor) => hoja.Reporte.Enviar(
                    hoja.Entrega, datos.Explicaciones ?? [], hoja.Catalogo, hoja.Anterior?.Trabajadores, autor)))
            .WithSummary("Enviar a revisión. Cada aviso pide una explicación");
    }

    private static async Task<List<EntregaResumen>> ListarAsync(string? mes, ClaimsPrincipal yo, InfMenDb db, CancellationToken cancelacion)
    {
        var id = yo.Id();
        var reportes = db.Reportes.AsNoTracking();
        if (mes is null)
        {
            reportes = reportes.Where(r => r.Entregas.Any(e => e.MedicoId == id && (e.Estado == EstadoEntrega.Borrador || e.Estado == EstadoEntrega.Devuelta)));
        }
        else
        {
            var elegido = Mes.Crear(mes);
            reportes = reportes.Where(r => r.Mes == elegido && r.Entregas.Any(e => e.MedicoId == id && e.Estado != EstadoEntrega.Retirada));
        }

        var catalogo = await db.CargarCatalogoAsync(cancelacion);
        var encontrados = await reportes.Include(r => r.Empresa).Include(r => r.Entregas.Where(e => e.MedicoId == id)).ThenInclude(e => e.Valores)
            .OrderBy(r => r.Mes).ThenBy(r => r.Empresa.RazonSocial).ToListAsync(cancelacion);
        return [.. encontrados.Select(r => Resumir(r, r.Entregas.Single(), catalogo))];
    }

    private static EntregaResumen Resumir(Reporte reporte, Entrega entrega, CatalogoVigente catalogo) => new(
        entrega.Id, reporte.Id, ReporteConsultas.Empresa(reporte), reporte.Mes.ToString(), reporte.Mes.Limite, entrega.Estado, reporte.EsTitular(entrega),
        entrega.Valores.Count, catalogo.QueLlena(reporte.EsTitular(entrega)).Count, entrega.Observacion);

    /// <summary>Carga una entrega que puedo llenar, aplica el cambio y la devuelve como quedó.</summary>
    private static async Task<Results<Ok<EntregaDetalle>, NotFound>> CambiarAsync(Pedido pedido, Action<Hoja, Autor> cambio)
    {
        var (id, yo, db, _, cancelacion) = pedido;
        var (medico, deCualquiera) = (yo.Id(), yo.Administra());
        var reporte = await db.Reportes.Completos()
            .SingleOrDefaultAsync(r => r.Entregas.Any(e => e.Id == id && (deCualquiera || e.MedicoId == medico) && e.Estado != EstadoEntrega.Retirada), cancelacion);
        if (reporte is null) return TypedResults.NotFound();

        var catalogo = await db.CargarCatalogoAsync(cancelacion);
        var hoja = new Hoja(reporte, reporte.Entregas.Single(e => e.Id == id), catalogo, await db.ConsolidadoAnteriorAsync(reporte, catalogo, cancelacion));
        cambio(hoja, pedido.Autor);
        await db.SaveChangesAsync(cancelacion);
        return TypedResults.Ok(Detallar(hoja));
    }

    private static EntregaDetalle Detallar(Hoja hoja)
    {
        var (reporte, entrega, catalogo, _) = hoja;
        var resumen = Resumir(reporte, entrega, catalogo);
        var indicadores = catalogo.QueLlena(resumen.EsTitular);
        return new EntregaDetalle(
            resumen.Id, resumen.ReporteId, entrega.Medico.Nombre, resumen.Empresa, resumen.Mes, resumen.Limite, resumen.Estado, resumen.EsTitular, resumen.Llenos, resumen.Total, resumen.Observacion,
            [.. indicadores.Select(i => Campo(hoja, i))],
            [.. entrega.Avisos(indicadores, hoja.Anterior?.Trabajadores).Select(a => new AvisoDeEntrega(
                a.Regla, a.Mensaje, a.Codigos, entrega.Explicaciones.FirstOrDefault(e => e.Regla == a.Regla)?.Texto))]);
    }

    private static ValorDto Campo(Hoja hoja, Indicador indicador)
    {
        var valor = hoja.Entrega.ValorDe(indicador);
        return new ValorDto(indicador.Codigo, valor?.Cantidad, valor?.Detalle, hoja.Anterior?.ParaComparar(indicador, hoja.Entrega.MedicoId));
    }
}

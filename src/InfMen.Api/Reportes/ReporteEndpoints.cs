using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Reportes;

public static class ReporteEndpoints
{
    public static void MapReportes(this IEndpointRouteBuilder rutas)
    {
        var reportes = rutas.MapGroup("/api/reportes").WithTags("Reportes del mes");
        reportes.MapGet("", (string? mes, InfMenDb db, Calendario calendario, CancellationToken cancelacion) =>
                db.TableroAsync(mes is null ? calendario.MesPorReportar : Mes.Crear(mes), cancelacion))
            .RequireAuthorization(Permisos.VerTodo).WithSummary("Tablero del mes: cómo va cada empresa. Sin mes, el último que terminó");
        reportes.MapGet("examenes", (string? hasta, InfMenDb db, Calendario calendario, CancellationToken cancelacion) =>
                db.ExamenesPorMesAsync(hasta is null ? calendario.MesPorReportar : Mes.Crear(hasta), cancelacion))
            .RequireAuthorization(Permisos.VerTodo).WithSummary("Exámenes hechos en los últimos seis meses, en todas las empresas");
        reportes.MapGet("{id:int}", VerAsync).WithSummary("El reporte sumado, con lo que puso cada médico");
        reportes.MapGet("{id:int}/historial", HistorialAsync).RequireAuthorization(Permisos.VerTodo).WithSummary("Quién hizo qué, cuándo y por qué");

        var supervisor = rutas.MapGroup("/api/reportes").WithTags("Reportes del mes").RequireAuthorization(Permisos.SoloSupervisor);
        supervisor.MapPost("abrir", AbrirAsync).WithSummary("Abrir un mes. Se puede repetir: solo agrega lo que falta");
        supervisor.MapPost("{id:int}/entregas/{entregaId:int}/devolver", (int entregaId, MotivoDatos datos, [AsParameters] Pedido pedido) =>
                CambiarEntregaAsync(pedido, entregaId, (reporte, entrega, autor) => reporte.Devolver(entrega, datos.Motivo, autor)))
            .WithSummary("Devolver una entrega para que el médico la corrija");
        supervisor.MapPost("{id:int}/entregas/{entregaId:int}/retirar", (int entregaId, MotivoDatos datos, [AsParameters] Pedido pedido) =>
                CambiarEntregaAsync(pedido, entregaId, (reporte, entrega, autor) => reporte.Retirar(entrega, datos.Motivo, autor)))
            .WithSummary("Retirar la entrega de un médico ausente. Para volver a incluirla, devuélvela");
        supervisor.MapPut("{id:int}/titular", (TitularDatos datos, [AsParameters] Pedido pedido) =>
                CambiarAsync(pedido, (reporte, catalogo, autor) => { reporte.CambiarTitular(datos.MedicoId ?? 0, datos.Motivo, catalogo, autor); return true; }))
            .WithSummary("Cambiar el titular solo en este mes");
        supervisor.MapPost("{id:int}/cerrar", ([AsParameters] Pedido pedido) =>
                CambiarAsync(pedido, (reporte, _, autor) => { reporte.Cerrar(autor); return true; }))
            .WithSummary("Cerrar el reporte");
        supervisor.MapPost("{id:int}/reabrir", (MotivoDatos datos, [AsParameters] Pedido pedido) =>
                CambiarAsync(pedido, (reporte, _, autor) => { reporte.Reabrir(datos.Motivo, autor); return true; }))
            .WithSummary("Reabrir un reporte cerrado");
    }

    private static async Task<Results<Ok<ReporteDetalle>, NotFound>> VerAsync(
        int id, ClaimsPrincipal yo, InfMenDb db, Calendario calendario, CancellationToken cancelacion) =>
        await db.DetallarAsync(db.ReportesVisiblesPara(yo, calendario.Hoy), id, cancelacion) is { } reporte ? TypedResults.Ok(reporte) : TypedResults.NotFound();

    /// <summary>Todo reporte nace con un movimiento: si no hay ninguno, no existe.</summary>
    private static async Task<Results<Ok<List<MovimientoDto>>, NotFound>> HistorialAsync(int id, InfMenDb db, CancellationToken cancelacion) =>
        await db.HistorialAsync(id, cancelacion) is { Count: > 0 } historial ? TypedResults.Ok(historial) : TypedResults.NotFound();

    private static async Task<Tablero> AbrirAsync(AbrirDatos datos, ClaimsPrincipal yo, InfMenDb db, Calendario calendario, CancellationToken cancelacion)
    {
        var mes = Mes.Crear(datos.Mes);
        await db.AbrirAsync(mes, yo.Id(), calendario, cancelacion);
        return await db.TableroAsync(mes, cancelacion);
    }

    private static Task<Results<Ok<ReporteDetalle>, NotFound>> CambiarEntregaAsync(Pedido pedido, int entregaId, Action<Reporte, Entrega, Autor> cambio) =>
        CambiarAsync(pedido, (reporte, _, autor) =>
        {
            if (reporte.Entregas.SingleOrDefault(e => e.Id == entregaId) is not { } entrega) return false;
            cambio(reporte, entrega, autor);
            return true;
        });

    /// <summary>Carga el reporte completo, aplica el cambio y lo devuelve como quedó.</summary>
    private static async Task<Results<Ok<ReporteDetalle>, NotFound>> CambiarAsync(Pedido pedido, Func<Reporte, CatalogoVigente, Autor, bool> cambio)
    {
        var (id, _, db, _, cancelacion) = pedido;
        var reporte = await db.Reportes.Completos().SingleOrDefaultAsync(r => r.Id == id, cancelacion);
        if (reporte is null || !cambio(reporte, await db.CargarCatalogoAsync(cancelacion), pedido.Autor)) return TypedResults.NotFound();

        await db.SaveChangesAsync(cancelacion);
        return TypedResults.Ok(await db.DetallarAsync(db.Reportes, id, cancelacion));
    }
}

using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Api.Empresas;
using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Reportes;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Reportes;

public static class ReporteConsultas
{
    private const int MesesDelGrafico = 6;

    public static async Task<CatalogoVigente> CargarCatalogoAsync(this InfMenDb db, CancellationToken cancelacion) =>
        new(await db.Secciones.AsNoTracking().Include(s => s.Indicadores).ToListAsync(cancelacion));

    /// <summary>Con todo lo que hace falta para aplicar las reglas y sumar.</summary>
    public static IQueryable<Reporte> Completos(this IQueryable<Reporte> reportes) =>
        reportes
            .Include(r => r.Empresa)
            .Include(r => r.Orden)
            .Include(r => r.CerradoPor)
            .Include(r => r.Entregas).ThenInclude(e => e.Medico)
            .Include(r => r.Entregas).ThenInclude(e => e.Valores)
            .AsSplitQuery();

    /// <summary>El médico ve los reportes en que participa y los de las órdenes que atiende hoy.</summary>
    public static IQueryable<Reporte> ReportesVisiblesPara(this InfMenDb db, ClaimsPrincipal yo, DateOnly hoy)
    {
        if (yo.Supervisa()) return db.Reportes;

        var id = yo.Id();
        var mias = db.Set<Asignacion>().Where(EmpresaConsultas.DeHoy(id, hoy));
        return db.Reportes.Where(r =>
            r.Entregas.Any(e => e.MedicoId == id && e.Estado != EstadoEntrega.Retirada)
            || mias.Any(a => a.EmpresaId == r.EmpresaId && (!a.Ordenes.Any() || a.Ordenes.Any(o => o.Id == r.OrdenId))));
    }

    public static async Task<Tablero> TableroAsync(this InfMenDb db, Mes mes, CancellationToken cancelacion)
    {
        var catalogo = await db.CargarCatalogoAsync(cancelacion);
        var delMes = db.Reportes.AsNoTracking().Where(r => r.Mes == mes);
        var reportes = await delMes.Include(r => r.Empresa).Include(r => r.Entregas).ThenInclude(e => e.Medico)
            .OrderBy(r => r.Empresa.RazonSocial).ThenBy(r => r.OrdenNumero).ToListAsync(cancelacion);
        var llenos = await delMes.SelectMany(r => r.Entregas).Select(e => new { e.Id, Llenos = e.Valores.Count }).ToDictionaryAsync(e => e.Id, e => e.Llenos, cancelacion);
        var empresas = await db.Empresas.AsNoTracking().Include(e => e.Ordenes).Where(e => e.Activa).OrderBy(e => e.RazonSocial).ToListAsync(cancelacion);

        return new Tablero(
            mes.ToString(), mes.Limite,
            [.. reportes.Select(r => new ReporteResumen(r.Id, Empresa(r), r.OrdenNumero, r.Estado, Avances(r, catalogo, e => llenos[e.Id])))],
            [.. empresas.SelectMany(e => SinReporte(e, mes, [.. reportes.Where(r => r.EmpresaId == e.Id).Select(r => r.OrdenId)]))]);
    }

    /// <summary>Los últimos meses hasta el que se pide, del más antiguo al más nuevo.</summary>
    public static async Task<List<ExamenesDelMes>> ExamenesPorMesAsync(this InfMenDb db, Mes hasta, CancellationToken cancelacion)
    {
        var meses = new List<Mes> { hasta };
        while (meses.Count < MesesDelGrafico) meses.Insert(0, meses[0].Anterior);

        var hechos = db.Secciones.SelectMany(s => s.Indicadores).Where(i => Grupos.ExamenesHechos.Contains(i.Codigo)).Select(i => i.Id);
        var totales = await (
            from reporte in db.Reportes
            where meses.Contains(reporte.Mes)
            from entrega in reporte.Entregas
            where entrega.Estado != EstadoEntrega.Retirada
            from valor in entrega.Valores
            where hechos.Contains(valor.IndicadorId)
            group (long)valor.Cantidad by reporte.Mes).ToDictionaryAsync(g => g.Key, g => g.Sum(), cancelacion);
        return [.. meses.Select(m => new ExamenesDelMes(m.ToString(), totales.TryGetValue(m, out var total) ? total : null))];
    }

    /// <summary>Nulo si no hay un reporte con ese id entre los que se pasan.</summary>
    public static async Task<ReporteDetalle?> DetallarAsync(this InfMenDb db, IQueryable<Reporte> visibles, int id, CancellationToken cancelacion)
    {
        if (await visibles.AsNoTracking().Completos().SingleOrDefaultAsync(r => r.Id == id, cancelacion) is not { } reporte) return null;

        var catalogo = await db.CargarCatalogoAsync(cancelacion);
        var consolidado = new Consolidado(reporte, catalogo);
        return new ReporteDetalle(
            reporte.Id, Empresa(reporte), reporte.Mes.ToString(), reporte.Mes.Limite, reporte.OrdenNumero, reporte.Estado, reporte.CerradoPor?.Nombre, reporte.CerradoEl,
            Avances(reporte, catalogo, e => e.Valores.Count),
            [.. consolidado.Lineas.Select(l => new LineaDto(
                l.Indicador.Codigo, l.Total, [.. l.Partes.Select(p => new ParteDto(p.Entrega.MedicoId, p.Entrega.Medico.Nombre, p.Valor.Cantidad, p.Valor.Detalle))]))],
            consolidado.Calculados);
    }

    public static async Task<List<MovimientoDto>> HistorialAsync(this InfMenDb db, int id, CancellationToken cancelacion) =>
        await db.Reportes.Where(r => r.Id == id).SelectMany(r => r.Movimientos).OrderBy(m => m.Id)
            .Select(m => new MovimientoDto(
                m.Cuando, m.Usuario == null ? "Sistema" : m.Usuario.Nombre, m.Accion, m.Medico == null ? null : m.Medico.Nombre, m.Codigo, m.Antes, m.Despues, m.Motivo))
            .ToListAsync(cancelacion);

    /// <summary>El mes anterior, sumado. Nulo si no hubo un reporte con el que se pueda comparar.</summary>
    public static async Task<Consolidado?> ConsolidadoAnteriorAsync(this InfMenDb db, Reporte reporte, CatalogoVigente catalogo, CancellationToken cancelacion) =>
        reporte.Anterior(await db.DeEmpresaAsync(reporte.EmpresaId, reporte.Mes.Anterior, cancelacion)) is { } anterior ? new Consolidado(anterior, catalogo) : null;

    /// <summary>Nulo si esa empresa no tiene reportes ese mes.</summary>
    public static async Task<ReporteDeEmpresa?> SumarEmpresaAsync(this InfMenDb db, int empresaId, Mes mes, CancellationToken cancelacion)
    {
        var reportes = await db.DeEmpresaAsync(empresaId, mes, cancelacion);
        if (reportes.Count == 0) return null;

        var suma = new ConsolidadoDeEmpresa(reportes, await db.CargarCatalogoAsync(cancelacion));
        return new ReporteDeEmpresa(
            Empresa(reportes[0]), mes.ToString(),
            [.. reportes.Select(r => new OrdenDelMes(r.Id, r.OrdenNumero, r.Estado, suma.AlCierre(r)))],
            [.. suma.Lineas.Select(l => new LineaDeEmpresaDto(l.Indicador.Codigo, l.Total, [.. l.Partes.Select(p => new ParteDeOrdenDto(p.Reporte.Id, p.Cantidad))]))],
            suma.Calculados);
    }

    private static Task<List<Reporte>> DeEmpresaAsync(this InfMenDb db, int empresaId, Mes mes, CancellationToken cancelacion) =>
        db.Reportes.AsNoTracking().Completos().Where(r => r.EmpresaId == empresaId && r.Mes == mes).OrderBy(r => r.OrdenNumero).ToListAsync(cancelacion);

    public static EmpresaBreve Empresa(Reporte reporte) => new(reporte.EmpresaId, reporte.Empresa.RazonSocial);

    /// <summary>Las órdenes sin reporte, con lo que les falta. Si la empresa no tiene órdenes ni reportes ese mes, lo dice.</summary>
    private static IEnumerable<EmpresaSinReporte> SinReporte(Empresa empresa, Mes mes, HashSet<int> abiertas)
    {
        var ordenes = empresa.OrdenesDe(mes).ToList();
        if (ordenes.Count == 0 && abiertas.Count == 0) return [new(empresa.Id, empresa.RazonSocial, null, QueFalta.Orden, "No tiene orden de servicio en ese mes.")];
        return ordenes.Where(o => !abiertas.Contains(o.Id)).OrderBy(o => o.Numero).Select(o => o.TitularId is null
            ? new EmpresaSinReporte(empresa.Id, empresa.RazonSocial, o.Numero, QueFalta.Titular, "Falta elegir a su médico titular. Sin él no se abre el mes.")
            : new EmpresaSinReporte(empresa.Id, empresa.RazonSocial, o.Numero, QueFalta.Abrir, "Falta abrir el mes."));
    }

    private static List<Avance> Avances(Reporte reporte, CatalogoVigente catalogo, Func<Entrega, int> llenos) =>
        [.. reporte.Entregas
            .OrderByDescending(reporte.EsTitular).ThenBy(e => e.Medico.Nombre).ThenBy(e => e.MedicoId)
            .Select(e => new Avance(
                e.Id, new MedicoDto(e.MedicoId, e.Medico.Nombre, e.Medico.Activo), reporte.EsTitular(e), e.Estado,
                llenos(e), catalogo.QueLlena(reporte.EsTitular(e)).Count, e.EnviadaEl, e.Observacion))];
}

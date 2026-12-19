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
        var deCifras = catalogo.Indicadores.Where(i => Grupos.DeCifras.Contains(i.Codigo)).Select(i => i.Id).ToList();
        var anterior = mes.Anterior;
        var deDosMeses = await db.Reportes.AsNoTracking().Where(r => r.Mes == mes || r.Mes == anterior)
            .Include(r => r.Empresa).Include(r => r.Orden).Include(r => r.Entregas).ThenInclude(e => e.Medico)
            .Include(r => r.Entregas).ThenInclude(e => e.Valores.Where(v => deCifras.Contains(v.IndicadorId)))
            .AsSplitQuery().OrderBy(r => r.Empresa.RazonSocial).ThenBy(r => r.OrdenNumero).ToListAsync(cancelacion);
        var reportes = deDosMeses.Where(r => r.Mes == mes).ToList();
        var llenos = await db.Reportes.Where(r => r.Mes == mes).SelectMany(r => r.Entregas).Select(e => new { e.Id, Llenos = e.Valores.Count }).ToDictionaryAsync(e => e.Id, e => e.Llenos, cancelacion);
        var empresas = await db.Empresas.AsNoTracking().Include(e => e.Ordenes).Where(e => e.Activa).OrderBy(e => e.RazonSocial).ToListAsync(cancelacion);

        return new Tablero(
            mes.ToString(), mes.Limite,
            [.. reportes.Select(r => new ReporteResumen(r.Id, Empresa(r), r.OrdenNumero, r.Estado, Examenes(r, catalogo), Avances(r, catalogo, e => llenos[e.Id])))],
            [.. empresas.SelectMany(e => SinReporte(e, mes, [.. reportes.Where(r => r.EmpresaId == e.Id).Select(r => r.OrdenId)]))],
            DeTodas(reportes, catalogo), DeTodas(deDosMeses.Where(r => r.Mes == anterior), catalogo));
    }

    /// <summary>Cada empresa se suma con sus reglas, y después se juntan.</summary>
    private static Cifras DeTodas(IEnumerable<Reporte> reportes, CatalogoVigente catalogo)
    {
        var empresas = reportes.GroupBy(r => r.EmpresaId).Select(g => new ConsolidadoDeEmpresa([.. g], catalogo)).ToList();
        return Cifras.De(codigo => empresas.Select(e => e.Total(codigo)).LoQueHay());
    }

    private static long? Examenes(Reporte reporte, CatalogoVigente catalogo) => Cifras.De(new Consolidado(reporte, catalogo).Total).Examenes;

    /// <summary>Los últimos meses hasta el que se pide, del más antiguo al más nuevo.</summary>
    /// <param name="elegida">Qué órdenes se miran aparte del total.</param>
    public static async Task<List<ExamenesDelMes>> ExamenesPorMesAsync(
        this InfMenDb db, IQueryable<Reporte> reportes, Mes hasta, Func<int, bool> elegida, CancellationToken cancelacion)
    {
        var meses = new List<Mes> { hasta };
        while (meses.Count < MesesDelGrafico) meses.Insert(0, meses[0].Anterior);

        var hechos = db.Secciones.SelectMany(s => s.Indicadores).Where(i => Grupos.ExamenesHechos.Contains(i.Codigo)).Select(i => i.Id);
        var totales = await (
            from reporte in reportes
            where meses.Contains(reporte.Mes)
            from entrega in reporte.Entregas
            where entrega.Estado != EstadoEntrega.Retirada
            from valor in entrega.Valores
            where hechos.Contains(valor.IndicadorId)
            group (long)valor.Cantidad by new { reporte.Mes, reporte.OrdenId } into g
            select new { g.Key.Mes, g.Key.OrdenId, Hechos = (long?)g.Sum() }).ToListAsync(cancelacion);
        return [.. meses.Select(m => new ExamenesDelMes(
            m.ToString(), totales.Where(t => t.Mes == m).Select(t => t.Hechos).LoQueHay(), totales.Where(t => t.Mes == m && elegida(t.OrdenId)).Select(t => t.Hechos).LoQueHay()))];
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

    /// <summary>Nulo si esa empresa no existe.</summary>
    /// <param name="elegidas">Los ids de las órdenes que se suman. Si ese mes no hay ninguna de ellas, o son las únicas, se suman todas.</param>
    public static async Task<ReporteDeEmpresa?> SumarEmpresaAsync(this InfMenDb db, int empresaId, Mes mes, int[] elegidas, CancellationToken cancelacion)
    {
        if (await db.Empresas.AsNoTracking().Include(e => e.Ordenes).SingleOrDefaultAsync(e => e.Id == empresaId, cancelacion) is not { } empresa) return null;

        var catalogo = await db.CargarCatalogoAsync(cancelacion);
        var reportes = await db.DeEmpresaAsync(empresaId, mes, cancelacion);
        var filtro = reportes.Select(r => r.OrdenId).Intersect(elegidas).ToHashSet();
        bool Elegida(int orden) => filtro.Count == 0 || filtro.Count == reportes.Count || filtro.Contains(orden);
        ConsolidadoDeEmpresa Sumar(IEnumerable<Reporte> varios) => new([.. varios.Where(r => Elegida(r.OrdenId))], catalogo);

        var suma = Sumar(reportes);
        return new ReporteDeEmpresa(
            new EmpresaBreve(empresa.Id, empresa.RazonSocial), mes.ToString(),
            [.. reportes.Select(r => new OrdenDelMes(r.OrdenId, r.Id, r.OrdenNumero, r.Estado, Elegida(r.OrdenId), suma.AlCierre(r), Examenes(r, catalogo)))],
            empresa.Activa ? [.. SinReporte(empresa, mes, [.. reportes.Select(r => r.OrdenId)])] : [],
            Cifras.De(suma.Total), Cifras.De(Sumar(await db.DeEmpresaAsync(empresaId, mes.Anterior, cancelacion)).Total),
            await db.ExamenesPorMesAsync(db.Reportes.Where(r => r.EmpresaId == empresaId), mes, Elegida, cancelacion),
            Calculados.Resultados(suma.Total), Calculados.Cronicas(suma.Total),
            [.. suma.Lineas.Select(l => new LineaDeEmpresaDto(l.Indicador.Codigo, l.Total, [.. l.Partes.Select(p => new ParteDeOrdenDto(p.Reporte.Id, p.Cantidad))]))]);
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

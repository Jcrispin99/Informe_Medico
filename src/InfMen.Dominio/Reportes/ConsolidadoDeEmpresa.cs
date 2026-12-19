using InfMen.Dominio.Catalogo;

namespace InfMen.Dominio.Reportes;

/// <summary>Lo que aporta una orden a un indicador.</summary>
public sealed record ParteDeOrden(Reporte Reporte, long Cantidad);

public sealed record LineaDeEmpresa(Indicador Indicador, IReadOnlyList<ParteDeOrden> Partes, long? Total);

/// <summary>
/// La suma de los reportes de una empresa en un mes, uno por orden. Cada orden tiene otros trabajadores, así que todo se suma.
/// La excepción es lo que se cuenta al cierre del mes: una orden que terminó antes ya no lo tiene, y al renovarse contaría dos veces a los mismos.
/// </summary>
public sealed class ConsolidadoDeEmpresa
{
    private readonly HashSet<Reporte> _alCierre;

    public ConsolidadoDeEmpresa(IReadOnlyList<Reporte> reportes, CatalogoVigente catalogo)
    {
        _alCierre = [.. reportes.Where(r => r.LlegoAlCierre)];
        // Si ninguna llegó al cierre, vale lo que dejaron al terminar.
        if (_alCierre.Count == 0) _alCierre = [.. reportes];

        var sumados = reportes.Select(r => (Reporte: r, Suma: new Consolidado(r, catalogo))).ToList();
        Lineas = [.. catalogo.Indicadores.Select(i => Juntar(i, [.. from s in sumados where s.Suma.Total(i.Codigo) is not null select new ParteDeOrden(s.Reporte, s.Suma.Total(i.Codigo)!.Value)]))];
        var totales = Lineas.ToDictionary(l => l.Indicador.Codigo, l => l.Total);
        Calculados = Reportes.Calculados.De(codigo => totales.GetValueOrDefault(codigo));
    }

    public IReadOnlyList<LineaDeEmpresa> Lineas { get; }
    public IReadOnlyList<Calculado> Calculados { get; }

    /// <summary>Si los datos al cierre del mes de ese reporte entran en la suma.</summary>
    public bool AlCierre(Reporte reporte) => _alCierre.Contains(reporte);

    private LineaDeEmpresa Juntar(Indicador indicador, IReadOnlyList<ParteDeOrden> partes)
    {
        var cuentan = partes.Where(p => indicador.Anual != AcumuladoAnual.UltimoMes || AlCierre(p.Reporte)).ToList();
        return new LineaDeEmpresa(indicador, partes, cuentan.Count == 0 ? null : cuentan.Sum(p => p.Cantidad));
    }
}

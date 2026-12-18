using InfMen.Dominio.Catalogo;

namespace InfMen.Dominio.Reportes;

public sealed record Parte(Entrega Entrega, Valor Valor);

/// <summary>Un indicador con lo que puso cada médico. Sin partes, nadie lo llenó todavía.</summary>
public sealed record Linea(Indicador Indicador, IReadOnlyList<Parte> Partes)
{
    public long? Total => Partes.Count == 0 ? null : Partes.Sum(p => (long)p.Valor.Cantidad);
}

/// <summary>
/// El reporte sumado. Se calcula siempre desde las entregas y no se guarda, para que no difiera de lo que pusieron los médicos.
/// Los datos de toda la empresa están solo en la entrega del titular, así que no se suman dos veces.
/// </summary>
public sealed class Consolidado
{
    private readonly Dictionary<string, Linea> _porCodigo;

    public Consolidado(Reporte reporte, CatalogoVigente catalogo)
    {
        var activas = reporte.Entregas.Where(e => e.Estado != EstadoEntrega.Retirada).ToList();
        Lineas = [.. catalogo.Indicadores.Select(i => new Linea(i, [.. activas.Where(e => e.ValorDe(i) is not null).Select(e => new Parte(e, e.ValorDe(i)!))]))];
        _porCodigo = Lineas.ToDictionary(l => l.Indicador.Codigo);
    }

    public IReadOnlyList<Linea> Lineas { get; }

    public long? Trabajadores => Total(Grupos.Trabajadores);

    /// <summary>Lo que conviene mostrarle al médico el mes siguiente: lo suyo, o el dato de la empresa si lo llena el titular.</summary>
    public long? ParaComparar(Indicador indicador, int medicoId)
    {
        var linea = _porCodigo[indicador.Codigo];
        return indicador.Llena == QuienLlena.Titular ? linea.Total : linea.Partes.FirstOrDefault(p => p.Entrega.MedicoId == medicoId)?.Valor.Cantidad;
    }

    public IReadOnlyList<Calculado> Calculados => Reportes.Calculados.De(Total);

    public IReadOnlyList<Aviso> Avisos(long? trabajadoresMesAnterior) => Reportes.Avisos.Revisar(Total, trabajadoresMesAnterior);

    private long? Total(string codigo) => _porCodigo.GetValueOrDefault(codigo)?.Total;
}

namespace InfMen.Dominio.Catalogo;

/// <summary>Los indicadores en el orden de la lista, y cuáles le tocan a cada quien.</summary>
public sealed class CatalogoVigente
{
    private readonly Dictionary<int, IReadOnlyList<Indicador>> _porSeccion;

    public CatalogoVigente(IEnumerable<Seccion> secciones)
    {
        _porSeccion = secciones.OrderBy(s => s.Numero).ToDictionary(s => s.Numero, IReadOnlyList<Indicador> (s) => [.. s.Indicadores.OrderBy(i => i.Orden)]);
        Indicadores = [.. _porSeccion.Values.SelectMany(i => i)];
    }

    public IReadOnlyList<Indicador> Indicadores { get; }

    /// <summary>Nulo si la sección no existe.</summary>
    public IReadOnlyList<Indicador>? DeSeccion(int numero) => _porSeccion.GetValueOrDefault(numero);

    /// <summary>El titular llena todo; los demás médicos, solo lo que se suma.</summary>
    public IReadOnlyList<Indicador> QueLlena(bool esTitular) => esTitular ? Indicadores : [.. Indicadores.Where(i => i.Llena == QuienLlena.CadaMedico)];
}

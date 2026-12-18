namespace InfMen.Dominio.Catalogo;

public sealed class Seccion
{
    private readonly List<Indicador> _indicadores = [];

    private Seccion(int numero, string nombre, string fuente)
    {
        Numero = numero;
        Nombre = nombre;
        Fuente = fuente;
    }

    public Seccion(int numero, string nombre, string fuente, IReadOnlyList<Indicador> indicadores) : this(numero, nombre, fuente)
    {
        for (var i = 0; i < indicadores.Count; i++) indicadores[i].Orden = i;
        _indicadores.AddRange(indicadores);
    }

    public int Numero { get; private set; }
    public string Nombre { get; private set; }

    /// <summary>De dónde saca el médico estos datos.</summary>
    public string Fuente { get; private set; }

    public IReadOnlyList<Indicador> Indicadores => _indicadores;

    /// <summary>Agrega los que no están, sin tocar los que ya existen: pueden tener correcciones del médico.</summary>
    public void AgregarFaltantes(IEnumerable<Indicador> indicadores) =>
        _indicadores.AddRange(indicadores.ExceptBy(_indicadores.Select(i => i.Codigo), i => i.Codigo).ToList());
}

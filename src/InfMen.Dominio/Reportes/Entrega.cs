using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Reportes;

public enum EstadoEntrega
{
    Borrador,
    Enviada,

    /// <summary>El supervisor pidió corregirla.</summary>
    Devuelta,

    /// <summary>El médico no participa este mes: sus valores no cuentan.</summary>
    Retirada
}

/// <summary>Lo que un médico llena para una empresa en un mes. Se cambia siempre a través de <see cref="Reporte"/>.</summary>
public sealed class Entrega
{
    private const int FaltantesQueSeMuestran = 10;

    private readonly List<Valor> _valores = [];
    private readonly List<Explicacion> _explicaciones = [];

    internal Entrega(int medicoId) => MedicoId = medicoId;

    public int Id { get; private set; }
    public int ReporteId { get; private set; }
    public int MedicoId { get; private set; }
    public Usuario Medico { get; private set; } = null!;
    public EstadoEntrega Estado { get; private set; }
    public DateTimeOffset? EnviadaEl { get; private set; }

    /// <summary>Lo que el supervisor le dice al médico al devolverla o retirarla.</summary>
    public string? Observacion { get; private set; }

    /// <summary>Cambia con cada modificación, para que dos ventanas abiertas no se pisen.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<Valor> Valores => _valores;
    public IReadOnlyList<Explicacion> Explicaciones => _explicaciones;

    public Valor? ValorDe(Indicador indicador) => _valores.Find(v => v.IndicadorId == indicador.Id);

    public IReadOnlyList<Indicador> Faltan(IEnumerable<Indicador> indicadores) => [.. indicadores.Where(i => ValorDe(i) is null)];

    public IReadOnlyList<Aviso> Avisos(IEnumerable<Indicador> indicadores, long? trabajadoresMesAnterior)
    {
        var porCodigo = indicadores.ToDictionary(i => i.Codigo, i => (long?)ValorDe(i)?.Cantidad);
        return Reportes.Avisos.Revisar(porCodigo.GetValueOrDefault, trabajadoresMesAnterior);
    }

    /// <returns>Lo que cambió de verdad.</returns>
    internal IReadOnlyList<(string Codigo, string? Antes, string? Despues)> Guardar(IEnumerable<ValorNuevo> nuevos, IReadOnlyList<Indicador> permitidos)
    {
        ExigirQueSePuedaLlenar();
        var cambios = new List<(string, string?, string?)>();
        foreach (var nuevo in nuevos)
        {
            var indicador = permitidos.FirstOrDefault(i => i.Codigo == nuevo.Codigo)
                ?? throw new ReglaIncumplidaException($"El indicador {nuevo.Codigo} no existe o lo llena solo el médico titular.");
            var antes = Escrito(indicador);
            Poner(indicador, nuevo);
            var despues = Escrito(indicador);
            if (antes != despues) cambios.Add((indicador.Codigo, antes, despues));
        }

        Version++;
        return cambios;
    }

    internal void Enviar(
        IReadOnlyList<Indicador> indicadores, long? trabajadoresMesAnterior, IReadOnlyDictionary<string, string?> explicaciones, DateTimeOffset cuando)
    {
        ExigirQueSePuedaLlenar();
        ExigirCompleta(indicadores);
        Explicar(Avisos(indicadores, trabajadoresMesAnterior), explicaciones);
        EnviadaEl = cuando;
        Quedar(EstadoEntrega.Enviada, observacion: null);
    }

    internal void Devolver(string observacion)
    {
        if (Estado is EstadoEntrega.Borrador or EstadoEntrega.Devuelta)
            throw new ReglaIncumplidaException("Esta entrega todavía no fue enviada: el médico aún puede cambiarla.");
        Quedar(EstadoEntrega.Devuelta, observacion);
    }

    internal void Retirar(string motivo)
    {
        if (Estado == EstadoEntrega.Retirada) throw new ReglaIncumplidaException("Esta entrega ya está retirada.");
        Quedar(EstadoEntrega.Retirada, motivo);
    }

    /// <summary>Le pasa a otra entrega los valores de esos indicadores.</summary>
    internal void Pasar(IEnumerable<Indicador> indicadores, Entrega nueva)
    {
        foreach (var valor in indicadores.Select(ValorDe).OfType<Valor>())
        {
            _valores.Remove(valor);
            nueva._valores.Add(new Valor(valor.IndicadorId, valor.Cantidad, valor.Detalle));
        }

        Version++;
        nueva.Version++;
    }

    private void Quedar(EstadoEntrega estado, string? observacion)
    {
        (Estado, Observacion) = (estado, observacion);
        Version++;
    }

    private string? Escrito(Indicador indicador) => ValorDe(indicador)?.ToString();

    private void Poner(Indicador indicador, ValorNuevo nuevo)
    {
        var detalle = Valor.DetalleValido(indicador, nuevo.Detalle);
        if (nuevo.Cantidad is { } cantidad) Escribir(indicador, Valor.CantidadValida(indicador.Codigo, cantidad), detalle);
        else if (detalle is null) _valores.RemoveAll(v => v.IndicadorId == indicador.Id);
        else throw new ReglaIncumplidaException($"Pon primero la cantidad de {indicador.Codigo}.");
    }

    private void Escribir(Indicador indicador, int cantidad, string? detalle)
    {
        if (ValorDe(indicador) is { } actual) actual.Cambiar(cantidad, detalle);
        else _valores.Add(new Valor(indicador.Id, cantidad, detalle));
    }

    private void ExigirQueSePuedaLlenar()
    {
        if (Estado is not (EstadoEntrega.Borrador or EstadoEntrega.Devuelta))
            throw new ReglaIncumplidaException("Esta entrega ya fue enviada. Para cambiarla, el supervisor debe devolverla.");
    }

    private void ExigirCompleta(IReadOnlyList<Indicador> indicadores)
    {
        var faltan = Faltan(indicadores).Select(i => i.Codigo).ToList();
        if (faltan.Count > 0)
        {
            var mas = faltan.Count > FaltantesQueSeMuestran ? "…" : ".";
            var cuantos = faltan.Count == 1 ? "Falta 1 indicador" : $"Faltan {faltan.Count} indicadores";
            throw new ReglaIncumplidaException($"{cuantos}: {string.Join(", ", faltan.Take(FaltantesQueSeMuestran))}{mas}");
        }

        var sinDetalle = indicadores.FirstOrDefault(i => i.PideDetalle && ValorDe(i) is { Cantidad: > 0, Detalle: null });
        if (sinDetalle is not null) throw new ReglaIncumplidaException($"Falta el detalle de {sinDetalle.Codigo}: {sinDetalle.Nombre}.");
    }

    private void Explicar(IReadOnlyList<Aviso> avisos, IReadOnlyDictionary<string, string?> textos)
    {
        _explicaciones.RemoveAll(e => avisos.All(a => a.Regla != e.Regla));
        foreach (var aviso in avisos)
        {
            var texto = Texto.Opcional(textos.GetValueOrDefault(aviso.Regla), $"la explicación de {aviso.Regla}", Explicacion.LargoTexto)
                ?? throw new ReglaIncumplidaException($"Corrige o explica el aviso {aviso.Regla}: {aviso.Mensaje}");
            if (_explicaciones.Find(e => e.Regla == aviso.Regla) is { } guardada) guardada.Cambiar(texto);
            else _explicaciones.Add(new Explicacion(aviso.Regla, texto));
        }
    }
}

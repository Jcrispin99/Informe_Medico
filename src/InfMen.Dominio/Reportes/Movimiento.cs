using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Reportes;

public enum Accion
{
    Abierto,
    ValorCambiado,
    Enviada,
    Devuelta,
    Retirada,
    TitularCambiado,
    Cerrado,
    Reabierto
}

/// <summary>Quién hace algo y cuándo. Sin usuario, fue el sistema.</summary>
public sealed record Autor(int? UsuarioId, DateTimeOffset Cuando);

/// <summary>Una línea del historial de un reporte. Solo se agregan; nunca se cambian.</summary>
public sealed class Movimiento
{
    public const int LargoMotivo = 500;

    /// <summary>La cantidad, dos puntos y el detalle.</summary>
    public const int LargoValor = Valor.LargoDetalle + 20;

    private Movimiento(Accion accion, int? usuarioId, DateTimeOffset cuando)
    {
        Accion = accion;
        UsuarioId = usuarioId;
        Cuando = cuando;
    }

    internal Movimiento(Accion accion, Autor autor) : this(accion, autor.UsuarioId, autor.Cuando) { }

    public int Id { get; private set; }
    public int ReporteId { get; private set; }
    public Accion Accion { get; private set; }
    public int? UsuarioId { get; private set; }
    public Usuario? Usuario { get; private set; }
    public DateTimeOffset Cuando { get; private set; }

    /// <summary>El médico dueño de la entrega, cuando el movimiento es sobre una.</summary>
    public int? MedicoId { get; internal init; }
    public Usuario? Medico { get; private set; }
    public string? Codigo { get; internal init; }
    public string? Antes { get; internal init; }
    public string? Despues { get; internal init; }
    public string? Motivo { get; internal init; }
}

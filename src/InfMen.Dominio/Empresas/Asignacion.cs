using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Empresas;

/// <summary>
/// Un médico atiende a una empresa durante un periodo. Las fechas son opcionales: sin ellas, atiende siempre.
/// Las órdenes también: sin ellas, atiende todas, incluso las que se agreguen después.
/// </summary>
public sealed class Asignacion
{
    private readonly List<OrdenServicio> _ordenes = [];

    private Asignacion(int medicoId, DateOnly? desde, DateOnly? hasta)
    {
        MedicoId = medicoId;
        Desde = desde;
        Hasta = hasta;
    }

    internal Asignacion(Usuario medico, Periodo periodo, IEnumerable<OrdenServicio> ordenes) : this(medico.Id, periodo.Desde, periodo.Hasta) => _ordenes.AddRange(ordenes);

    public int Id { get; private set; }
    public int EmpresaId { get; private set; }
    public int MedicoId { get; private set; }
    public Usuario Medico { get; private set; } = null!;
    public DateOnly? Desde { get; private set; }
    public DateOnly? Hasta { get; private set; }

    /// <summary>Las únicas órdenes que atiende. Vacío si las atiende todas.</summary>
    public IReadOnlyList<OrdenServicio> Ordenes => _ordenes;

    internal Periodo Periodo => new(Desde, Hasta);

    internal bool Atiende(OrdenServicio orden) => _ordenes.Count == 0 || _ordenes.Contains(orden);

    internal void Cambiar(Periodo periodo, IEnumerable<OrdenServicio> ordenes)
    {
        (Desde, Hasta) = (periodo.Desde, periodo.Hasta);
        _ordenes.Clear();
        _ordenes.AddRange(ordenes);
    }
}

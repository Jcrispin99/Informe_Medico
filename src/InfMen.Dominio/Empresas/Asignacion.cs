using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Empresas;

/// <summary>Un médico atiende a una empresa durante un periodo. Las fechas son opcionales: sin ellas, atiende siempre.</summary>
public sealed class Asignacion
{
    private Asignacion(int medicoId, DateOnly? desde, DateOnly? hasta)
    {
        MedicoId = medicoId;
        Desde = desde;
        Hasta = hasta;
    }

    internal Asignacion(Usuario medico, Periodo periodo) : this(medico.Id, periodo.Desde, periodo.Hasta) { }

    public int Id { get; private set; }
    public int EmpresaId { get; private set; }
    public int MedicoId { get; private set; }
    public Usuario Medico { get; private set; } = null!;
    public DateOnly? Desde { get; private set; }
    public DateOnly? Hasta { get; private set; }

    internal Periodo Periodo => new(Desde, Hasta);

    internal void Cambiar(Periodo periodo) => (Desde, Hasta) = (periodo.Desde, periodo.Hasta);
}

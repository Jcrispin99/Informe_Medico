using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Empresas;

public sealed class OrdenServicio
{
    public const int LargoNumero = 50;

    private OrdenServicio(string numero, DateOnly fechaContratacion, DateOnly? fechaFin, int? titularId)
    {
        Numero = numero;
        FechaContratacion = fechaContratacion;
        FechaFin = fechaFin;
        TitularId = titularId;
    }

    internal OrdenServicio(string? numero, Periodo periodo, int? titularId)
        : this(NumeroValido(numero), FechaValida(periodo), periodo.Hasta, titularId) { }

    public int Id { get; private set; }
    public int EmpresaId { get; private set; }
    public string Numero { get; private set; }
    public DateOnly FechaContratacion { get; private set; }
    public DateOnly? FechaFin { get; private set; }
    public int? TitularId { get; private set; }

    /// <summary>El médico que llena los datos de toda la orden: trabajadores, accidentes, descansos. Sin él, la orden todavía no abre ningún mes.</summary>
    public Usuario? Titular { get; private set; }

    internal Periodo Periodo => new(FechaContratacion, FechaFin);

    internal bool VigenteEl(DateOnly dia) => Periodo.SeCruzaCon(new Periodo(dia, dia));

    internal bool TerminoAlEmpezar(OrdenServicio otra) => FechaFin <= otra.FechaContratacion;

    internal void Cambiar(string? numero, Periodo periodo, int? titularId) =>
        (Numero, FechaContratacion, FechaFin, TitularId) = (NumeroValido(numero), FechaValida(periodo), periodo.Hasta, titularId);

    private static DateOnly FechaValida(Periodo periodo) => periodo.Desde ?? throw new ReglaIncumplidaException("Falta la fecha de contratación.");

    private static string NumeroValido(string? numero) => Texto.Obligatorio(numero, "el número de orden", LargoNumero);
}

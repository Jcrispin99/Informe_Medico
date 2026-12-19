using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Usuarios;

namespace InfMen.Api.Empresas;

public sealed record EmpresaDatos(
    string? Ruc, string? RazonSocial, string? NombreComercial = null, string? Direccion = null,
    string? Correo = null, string? Telefono = null, string? Contacto = null, bool? Activa = null)
{
    public DatosEmpresa Leer() => new(
        Dominio.Empresas.Ruc.Crear(Ruc), RazonSocial, NombreComercial, Direccion,
        string.IsNullOrWhiteSpace(Correo) ? null : Dominio.Usuarios.Correo.Crear(Correo), Telefono, Contacto);
}

/// <param name="Ordenes">Las únicas órdenes que atiende. Vacío o ausente, las atiende todas.</param>
public sealed record AsignacionDatos(int? MedicoId, DateOnly? Desde, DateOnly? Hasta, IReadOnlyList<int>? Ordenes = null)
{
    public Periodo Periodo() => new(Desde, Hasta);

    public IReadOnlyCollection<int> SoloOrdenes() => Ordenes ?? [];
}

public sealed record OrdenDatos(string? Numero, DateOnly? FechaContratacion, DateOnly? FechaFin, int? TitularId)
{
    public Periodo Periodo() => new(FechaContratacion, FechaFin);
}

public sealed record EmpresaResumen(
    int Id, string Ruc, string RazonSocial, string? NombreComercial, bool Activa, bool TieneLogo, IReadOnlyList<OrdenVigenteDto> OrdenesVigentes);

public sealed record OrdenVigenteDto(string Numero, string? Titular);

public sealed record EmpresaDetalle(
    int Id, string Ruc, string RazonSocial, string? NombreComercial, string? Direccion, string? Correo, string? Telefono,
    string? Contacto, bool Activa, bool TieneLogo, IReadOnlyList<OrdenDto> Ordenes, IReadOnlyList<AsignacionDto> Medicos);

public sealed record OrdenDto(int Id, string Numero, DateOnly FechaContratacion, DateOnly? FechaFin, MedicoDto? Titular);

/// <param name="Ordenes">Las únicas órdenes que atiende. Vacío si las atiende todas.</param>
public sealed record AsignacionDto(int Id, MedicoDto Medico, DateOnly? Desde, DateOnly? Hasta, IReadOnlyList<int> Ordenes);

public sealed record MedicoDto(int Id, string Nombre, bool Activo);

using System.Security.Claims;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Api.Empresas;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;

namespace InfMen.Api.Reportes;

/// <summary>Qué se quiere cambiar, quién lo pide y lo necesario para hacerlo.</summary>
internal sealed record Pedido(int Id, ClaimsPrincipal Yo, InfMenDb Db, Calendario Calendario, CancellationToken Cancelacion)
{
    public Autor Autor => new(Yo.Id(), Calendario.Ahora);
}

public sealed record AbrirDatos(string? Mes);

public sealed record ValoresDatos(List<ValorNuevo>? Valores)
{
    public List<ValorNuevo> Leer()
    {
        if (Valores is null) throw new ReglaIncumplidaException("Falta la lista de valores.");
        if (Valores.Exists(v => string.IsNullOrWhiteSpace(v?.Codigo))) throw new ReglaIncumplidaException("Cada valor debe decir de qué indicador es.");
        var repetido = Valores.GroupBy(v => v.Codigo).FirstOrDefault(g => g.Count() > 1);
        return repetido is null ? Valores : throw new ReglaIncumplidaException($"El indicador {repetido.Key} viene más de una vez.");
    }
}

public sealed record SinActividadDatos(int? Seccion);

public sealed record EnviarDatos(Dictionary<string, string?>? Explicaciones);

public sealed record MotivoDatos(string? Motivo);

public sealed record TitularDatos(int? MedicoId, string? Motivo);

public sealed record EmpresaBreve(int Id, string RazonSocial);

// --- Lo que ve el supervisor

public sealed record Tablero(string Mes, DateOnly Limite, IReadOnlyList<ReporteResumen> Reportes, IReadOnlyList<EmpresaSinReporte> SinReporte);

/// <summary>Exámenes hechos en todas las empresas. Sin total, nadie llenó ese mes.</summary>
public sealed record ExamenesDelMes(string Mes, long? Total);

public sealed record EmpresaSinReporte(int Id, string RazonSocial, bool TieneOrden, string Motivo);

public sealed record ReporteResumen(int Id, EmpresaBreve Empresa, EstadoReporte Estado, IReadOnlyList<Avance> Entregas);

/// <summary>Cómo va la entrega de un médico.</summary>
public sealed record Avance(
    int Id, MedicoDto Medico, bool EsTitular, EstadoEntrega Estado, int Llenos, int Total, DateTimeOffset? EnviadaEl, string? Observacion);

public sealed record ReporteDetalle(
    int Id, EmpresaBreve Empresa, string Mes, DateOnly Limite, string OrdenNumero, EstadoReporte Estado, string? CerradoPor, DateTimeOffset? CerradoEl,
    IReadOnlyList<Avance> Entregas, IReadOnlyList<LineaDto> Indicadores, IReadOnlyList<Calculado> Calculados, IReadOnlyList<AvisoDeReporte> Avisos);

public sealed record LineaDto(string Codigo, long? Total, IReadOnlyList<ParteDto> Partes);

public sealed record ParteDto(int MedicoId, string Medico, int Cantidad, string? Detalle);

public sealed record AvisoDeReporte(string Regla, string Mensaje, IReadOnlyList<string> Codigos, IReadOnlyList<ExplicacionDto> Explicaciones);

public sealed record ExplicacionDto(string Medico, string Texto);

public sealed record MovimientoDto(
    DateTimeOffset Cuando, string Quien, Accion Accion, string? Medico, string? Codigo, string? Antes, string? Despues, string? Motivo);

// --- Lo que ve el médico

public sealed record EntregaResumen(
    int Id, int ReporteId, EmpresaBreve Empresa, string Mes, DateOnly Limite, EstadoEntrega Estado, bool EsTitular, int Llenos, int Total, string? Observacion);

public sealed record EntregaDetalle(
    int Id, int ReporteId, string Medico, EmpresaBreve Empresa, string Mes, DateOnly Limite, EstadoEntrega Estado, bool EsTitular, int Llenos, int Total, string? Observacion,
    IReadOnlyList<ValorDto> Valores, IReadOnlyList<AvisoDeEntrega> Avisos);

/// <summary>Un campo por llenar. Sin cantidad, está vacío.</summary>
public sealed record ValorDto(string Codigo, int? Cantidad, string? Detalle, long? MesAnterior);

public sealed record AvisoDeEntrega(string Regla, string Mensaje, IReadOnlyList<string> Codigos, string? Explicacion);

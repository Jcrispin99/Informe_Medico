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

public sealed record MotivoDatos(string? Motivo);

public sealed record TitularDatos(int? MedicoId, string? Motivo);

public sealed record EmpresaBreve(int Id, string RazonSocial);

// --- Lo que ve el supervisor

/// <summary>Las cifras son de todas las empresas, y Anterior las del mes previo.</summary>
public sealed record Tablero(
    string Mes, DateOnly Limite, IReadOnlyList<ReporteResumen> Reportes, IReadOnlyList<EmpresaSinReporte> SinReporte, Cifras Cifras, Cifras Anterior);

/// <summary>Exámenes hechos en un mes: todos, y los de las órdenes elegidas. Sin total, nadie llenó ese mes.</summary>
public sealed record ExamenesDelMes(string Mes, long? Total, long? Elegidos);

/// <summary>Qué le falta a una empresa o a una de sus órdenes para tener el reporte de un mes.</summary>
public enum QueFalta { Orden, Titular, Abrir }

/// <summary>Una orden sin reporte o, sin número, una empresa que no tiene orden ese mes.</summary>
public sealed record EmpresaSinReporte(int Id, string RazonSocial, string? OrdenNumero, QueFalta Falta, string Motivo);

public sealed record ReporteResumen(int Id, EmpresaBreve Empresa, string OrdenNumero, EstadoReporte Estado, long? Examenes, IReadOnlyList<Avance> Entregas);

/// <summary>Cómo va la entrega de un médico.</summary>
public sealed record Avance(
    int Id, MedicoDto Medico, bool EsTitular, EstadoEntrega Estado, int Llenos, int Total, DateTimeOffset? EnviadaEl, string? Observacion);

public sealed record ReporteDetalle(
    int Id, EmpresaBreve Empresa, string Mes, DateOnly Limite, string OrdenNumero, EstadoReporte Estado, string? CerradoPor, DateTimeOffset? CerradoEl,
    IReadOnlyList<Avance> Entregas, IReadOnlyList<LineaDto> Indicadores, IReadOnlyList<Calculado> Calculados);

public sealed record LineaDto(string Codigo, long? Total, IReadOnlyList<ParteDto> Partes);

public sealed record ParteDto(int MedicoId, string Medico, int Cantidad, string? Detalle);

/// <summary>Una empresa en un mes: la suma de las órdenes elegidas. Las demás solo se nombran, con sus exámenes, para poder elegirlas.</summary>
public sealed record ReporteDeEmpresa(
    EmpresaBreve Empresa, string Mes, IReadOnlyList<OrdenDelMes> Ordenes, IReadOnlyList<EmpresaSinReporte> SinReporte,
    Cifras Cifras, Cifras Anterior, IReadOnlyList<ExamenesDelMes> Meses, IReadOnlyList<Resultado> Resultados, IReadOnlyList<Calculado> Cronicas,
    IReadOnlyList<LineaDeEmpresaDto> Indicadores);

/// <summary>AlCierre es falso si terminó antes de fin de mes y otra elegida siguió: lo que se cuenta al cierre, como el total de trabajadores, no se le suma.</summary>
public sealed record OrdenDelMes(int Id, int ReporteId, string Numero, EstadoReporte Estado, bool Elegida, bool AlCierre, long? Examenes);

public sealed record LineaDeEmpresaDto(string Codigo, long? Total, IReadOnlyList<ParteDeOrdenDto> Partes);

public sealed record ParteDeOrdenDto(int ReporteId, long Cantidad);

public sealed record MovimientoDto(
    DateTimeOffset Cuando, string Quien, Accion Accion, string? Medico, string? Codigo, string? Antes, string? Despues, string? Motivo);

// --- Lo que ve el médico

public sealed record EntregaResumen(
    int Id, int ReporteId, EmpresaBreve Empresa, string OrdenNumero, string Mes, DateOnly Limite, EstadoEntrega Estado, bool EsTitular, int Llenos, int Total, string? Observacion);

public sealed record EntregaDetalle(
    int Id, int ReporteId, string Medico, EmpresaBreve Empresa, string OrdenNumero, string Mes, DateOnly Limite, EstadoEntrega Estado, bool EsTitular, int Llenos, int Total, string? Observacion,
    IReadOnlyList<ValorDto> Valores);

/// <summary>Un campo por llenar. Sin cantidad, está vacío.</summary>
public sealed record ValorDto(string Codigo, int? Cantidad, string? Detalle, long? MesAnterior);

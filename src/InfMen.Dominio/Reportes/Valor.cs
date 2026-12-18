using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;

namespace InfMen.Dominio.Reportes;

/// <summary>Lo que llega de la pantalla. Sin cantidad, el campo queda vacío.</summary>
public sealed record ValorNuevo(string? Codigo, int? Cantidad, string? Detalle);

/// <summary>La cantidad que puso un médico en un indicador. Si el campo está vacío, no hay Valor: así 0 y vacío no se confunden.</summary>
public sealed class Valor
{
    public const int CantidadMaxima = 1_000_000;
    public const int LargoDetalle = 500;

    internal Valor(int indicadorId, int cantidad, string? detalle)
    {
        IndicadorId = indicadorId;
        Cantidad = cantidad;
        Detalle = detalle;
    }

    public int EntregaId { get; private set; }
    public int IndicadorId { get; private set; }
    public int Cantidad { get; private set; }
    public string? Detalle { get; private set; }

    internal void Cambiar(int cantidad, string? detalle) => (Cantidad, Detalle) = (cantidad, detalle);

    public override string ToString() => Detalle is null ? $"{Cantidad}" : $"{Cantidad}: {Detalle}";

    internal static int CantidadValida(string codigo, int cantidad) =>
        cantidad is >= 0 and <= CantidadMaxima
            ? cantidad
            : throw new ReglaIncumplidaException($"El indicador {codigo} debe ser un número entre 0 y {CantidadMaxima}.");

    internal static string? DetalleValido(Indicador indicador, string? detalle)
    {
        var limpio = Texto.Opcional(detalle, $"el detalle de {indicador.Codigo}", LargoDetalle);
        return limpio is null || indicador.PideDetalle
            ? limpio
            : throw new ReglaIncumplidaException($"El indicador {indicador.Codigo} no lleva detalle.");
    }
}

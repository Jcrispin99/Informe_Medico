namespace InfMen.Dominio.Reportes;

/// <summary>Por qué un número que no cuadra está bien, según el médico.</summary>
public sealed class Explicacion
{
    public const int LargoTexto = 500;

    internal Explicacion(string regla, string texto)
    {
        Regla = regla;
        Texto = texto;
    }

    public int EntregaId { get; private set; }
    public string Regla { get; private set; }
    public string Texto { get; private set; }

    internal void Cambiar(string texto) => Texto = texto;
}

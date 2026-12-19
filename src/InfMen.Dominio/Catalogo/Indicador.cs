namespace InfMen.Dominio.Catalogo;

public enum QuienLlena
{
    /// <summary>Cada médico pone lo suyo y el sistema suma.</summary>
    CadaMedico,

    /// <summary>Dato de toda la orden: un solo valor, lo pone el médico titular.</summary>
    Titular
}

public enum AcumuladoAnual
{
    Suma,

    /// <summary>Es una foto de la situación al cierre del mes: en el año vale el último mes cerrado.</summary>
    UltimoMes
}

public sealed class Indicador
{
    public Indicador(
        string codigo, string? subgrupo, string nombre, string unidad,
        QuienLlena llena, AcumuladoAnual anual, string queContar, bool pideDetalle = false)
    {
        Codigo = codigo;
        Subgrupo = subgrupo;
        Nombre = nombre;
        Unidad = unidad;
        Llena = llena;
        Anual = anual;
        QueContar = queContar;
        PideDetalle = pideDetalle;
    }

    public int Id { get; private set; }
    public string Codigo { get; private set; }
    public string? Subgrupo { get; private set; }
    public string Nombre { get; private set; }
    public string Unidad { get; private set; }
    public QuienLlena Llena { get; private set; }
    public AcumuladoAnual Anual { get; private set; }
    public string QueContar { get; private set; }
    public bool PideDetalle { get; private set; }

    /// <summary>Posición dentro de la sección, desde 0. El código no sirve para ordenar: "5.10" iría antes que "5.2".</summary>
    public int Orden { get; internal set; }
}

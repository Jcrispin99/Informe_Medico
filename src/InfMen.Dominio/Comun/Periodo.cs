namespace InfMen.Dominio.Comun;

/// <summary>Un rango de fechas que incluye ambos extremos. Sin fecha de fin, sigue vigente.</summary>
public sealed record Periodo
{
    public Periodo(DateOnly? desde, DateOnly? hasta)
    {
        Desde = desde ?? throw new ReglaIncumplidaException("Falta la fecha de inicio.");
        if (hasta < desde) throw new ReglaIncumplidaException("La fecha de fin no puede ser anterior a la de inicio.");
        Hasta = hasta;
    }

    public DateOnly Desde { get; }
    public DateOnly? Hasta { get; }

    private DateOnly Fin => Hasta ?? DateOnly.MaxValue;

    public bool SeCruzaCon(Periodo otro) => Desde <= otro.Fin && otro.Desde <= Fin;

    public bool LlegaAlFinDe(Periodo otro) => Desde <= otro.Fin && Fin >= otro.Fin;

    /// <summary>Los dos primeros elementos cuyas fechas se cruzan, si los hay.</summary>
    public static (T Antes, T Despues)? PrimerCruce<T>(IEnumerable<T> elementos, Func<T, Periodo> periodoDe)
    {
        // Ordenados por inicio, si hay algún cruce también lo hay entre dos vecinos.
        var ordenados = elementos.OrderBy(e => periodoDe(e).Desde).ToList();
        foreach (var (antes, despues) in ordenados.Zip(ordenados.Skip(1)))
        {
            if (periodoDe(antes).SeCruzaCon(periodoDe(despues))) return (antes, despues);
        }

        return null;
    }
}

namespace InfMen.Dominio.Reportes;

/// <summary>Un mes de un vistazo: de una orden, de una empresa o de todas. Suma lo que ya se llenó; nulo es que nadie puso nada.</summary>
public sealed record Cifras(long? Trabajadores, long? Examenes, long? DiasDeDescanso, long? RetirosProgramados, long? RetirosHechos)
{
    public static Cifras De(Func<string, long?> valor) => new(
        valor(Grupos.Trabajadores), Grupos.ExamenesHechos.Select(valor).LoQueHay(), Grupos.DiasDeDescanso.Select(valor).LoQueHay(),
        valor(Grupos.RetirosProgramados), valor(Grupos.RetirosHechos));
}

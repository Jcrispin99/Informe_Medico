using InfMen.Api.Reportes;
using InfMen.Dominio.Reportes;

namespace InfMen.Pruebas;

/// <summary>Lo que resume un mes de un vistazo, en todas las empresas. Comparten base, así que va en una sola prueba.</summary>
public sealed class CifrasDelMesPruebas(ApiDePrueba api) : CicloDelMes(api)
{
    private async Task<Tablero> Ver(string consulta = "") => await (await Supervisor.GetAsync($"/api/reportes{consulta}")).Leer<Tablero>();

    [Fact]
    public async Task El_tablero_suma_todas_las_empresas_y_lo_compara_con_el_mes_anterior()
    {
        var (una, deUna) = await Preparar();
        var (renovada, deRenovada) = await Preparar();
        await Terminar(renovada, deRenovada[0].Id, Pasado.Ultimo.AddDays(-1));
        await Ordenar(renovada, "OS-2", deRenovada[0].Id, Pasado.Ultimo);
        await Abrir(Pasado.Anterior);
        await Abrir();

        var vacio = await Ver();
        Assert.Equal(new Cifras(null, null, null, null, null), vacio.Cifras);
        Assert.All(vacio.Reportes, r => Assert.Null(r.Examenes));

        await Entregar(deUna[0], Pasado.Anterior, ("0.2", 90), ("1.1.1", 6));
        await Entregar(deUna[0], null, ("0.2", 100), ("1.1.1", 3), ("1.3.2", 4), ("1.3.3", 2), ("6.1", 10));
        await EntregarDe("OS-1", deRenovada[0], null, ("0.2", 50), ("1.2.1", 5));
        await EntregarDe("OS-2", deRenovada[0], null, ("0.2", 55), ("1.2.1", 7), ("6.5", 20));

        var tablero = await Ver();

        // La orden que se renovó dejó 50 trabajadores, que son los mismos de la nueva.
        Assert.Equal(new Cifras(155, 17, 30, 4, 2), tablero.Cifras);
        Assert.Equal(new Cifras(90, 6, 0, 0, 0), tablero.Anterior);
        Assert.Equal([5, 5, 7], tablero.Reportes.Where(r => r.Empresa.Id == una || r.Empresa.Id == renovada).Select(r => r.Examenes!.Value).Order());
        Assert.Equal(5, tablero.Reportes.Single(r => r.Empresa.Id == una).Examenes);
        Assert.Equal(new Cifras(null, null, null, null, null), (await Ver($"?mes={Pasado.Anterior}")).Anterior);
        Assert.Equal((71, 71), tablero.Reportes.Where(r => r.Empresa.Id == una).SelectMany(r => r.Entregas).Select(e => (e.Llenos, e.Total)).Single());
    }
}

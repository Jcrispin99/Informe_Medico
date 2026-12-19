using System.Net;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;

namespace InfMen.Pruebas;

/// <summary>El gráfico del inicio: cuántos exámenes se hicieron cada mes, sumando todas las empresas.</summary>
public sealed class ExamenesPorMesPruebas(ApiDePrueba api) : CicloDelMes(api)
{
    private async Task<List<ExamenesDelMes>> Pedir(string consulta = "") =>
        await (await Supervisor.GetAsync($"/api/reportes/examenes{consulta}")).Leer<List<ExamenesDelMes>>();

    [Fact]
    public async Task Suma_los_examenes_hechos_de_todas_las_empresas_y_deja_vacio_el_mes_sin_datos()
    {
        var (una, deUna) = await Preparar(2);
        var (_, deOtra) = await Preparar();
        var anterior = Pasado.Anterior;
        await Abrir(anterior);
        var reporte = await AbrirPara(una);
        await Entregar(deUna[0], null, ("1.1.1", 1), ("1.1.2", 2), ("1.1.3", 4), ("1.2.1", 8), ("1.2.2", 16), ("1.2.3", 32), ("1.3.3", 64), ("1.3.2", 64), ("1.3.1", 64));
        var retirada = await Entregar(deUna[1], null, ("1.1.1", 1000));
        await Entregar(deOtra[0], null, ("1.1.1", 200));
        await Entregar(deOtra[0], anterior, ("1.2.1", 5));
        await Retirar(reporte.Id, retirada.Id, "Estuvo de vacaciones");

        var meses = await Pedir();

        Assert.Equal(6, meses.Count);
        Assert.Equal([null, null, null, null, 5, 327], meses.Select(m => m.Total));
        Assert.Equal(meses.Select(m => m.Total), meses.Select(m => m.Elegidos));
        Assert.Equal([anterior.ToString(), Pasado.ToString()], meses.TakeLast(2).Select(m => m.Mes));
        Assert.Equal([5, 327], (await Pedir($"?hasta={Pasado}")).TakeLast(2).Select(m => m.Total));
        Assert.Equal([null, 5], (await Pedir($"?hasta={anterior}")).TakeLast(2).Select(m => m.Total));
    }

    [Fact]
    public async Task Un_medico_no_ve_la_suma_de_todas_las_empresas()
    {
        var (_, medicos) = await Preparar();
        await medicos[0].Cliente.GetAsync("/api/reportes/examenes").Rechaza(HttpStatusCode.Forbidden);
        await Supervisor.GetAsync("/api/reportes/examenes?hasta=ayer").Rechaza(HttpStatusCode.BadRequest, "2026-11");
    }
}

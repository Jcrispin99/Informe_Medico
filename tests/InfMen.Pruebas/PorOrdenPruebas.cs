using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;

namespace InfMen.Pruebas;

/// <summary>Cada orden de servicio tiene su reporte del mes. Los médicos son de la empresa, así que llenan en todas sus órdenes.</summary>
public sealed class PorOrdenPruebas(ApiDePrueba api) : CicloDelMes(api)
{
    /// <summary>Los reportes de la empresa en ese mes, por número de orden.</summary>
    private async Task<Dictionary<string, ReporteDetalle>> AbrirTodas(int empresa, Mes? mes = null)
    {
        var reportes = new Dictionary<string, ReporteDetalle>();
        foreach (var resumen in (await Abrir(mes)).Reportes.Where(r => r.Empresa.Id == empresa))
        {
            var reporte = await Ver(resumen.Id);
            reportes.Add(reporte.OrdenNumero, reporte);
        }

        return reportes;
    }

    private static int TitularDe(ReporteDetalle reporte) => reporte.Entregas.Single(e => e.EsTitular).Medico.Id;

    private static IEnumerable<int> MedicosDe(ReporteDetalle reporte) => reporte.Entregas.Select(e => e.Medico.Id).Order();

    [Fact]
    public async Task Dos_ordenes_a_la_vez_tienen_cada_una_su_reporte_con_los_medicos_de_la_empresa()
    {
        var (empresa, medicos) = await Preparar(2);
        await Ordenar(empresa, "OS-2", medicos[1].Id, Inicio);

        var reportes = await AbrirTodas(empresa);

        Assert.Equal(["OS-1", "OS-2"], reportes.Keys.Order());
        Assert.Equal((medicos[0].Id, medicos[1].Id), (TitularDe(reportes["OS-1"]), TitularDe(reportes["OS-2"])));
        Assert.All(reportes.Values, r => Assert.Equal(medicos.Select(m => m.Id).Order(), MedicosDe(r)));
        Assert.Equal(reportes.Values.Select(r => r.Id).Order(), (await AbrirTodas(empresa)).Values.Select(r => r.Id).Order());
    }

    [Fact]
    public async Task Una_orden_que_se_agrega_con_el_mes_ya_abierto_tambien_recibe_su_reporte()
    {
        var (empresa, medicos) = await Preparar();
        var primera = await AbrirPara(empresa);
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Ultimo);
        await Ordenar(empresa, "OS-3", medicos[0].Id, Pasado.Ultimo.AddDays(1));

        var reportes = await AbrirTodas(empresa);

        Assert.Equal(["OS-1", "OS-2"], reportes.Keys.Order());
        Assert.Equal(primera.Id, reportes["OS-1"].Id);
    }

    [Fact]
    public async Task Si_la_orden_se_renueva_a_mitad_de_mes_cada_una_reporta_con_quienes_atendieron_en_sus_fechas()
    {
        var (empresa, medicos) = await Preparar();
        var cambio = Pasado.Primero.AddDays(10);
        await Terminar(empresa, medicos[0].Id, cambio.AddDays(-1));
        var nuevo = await Contratar(empresa, cambio);
        var hastaElCambio = await Contratar(empresa, Inicio, cambio.AddDays(-1));
        await Ordenar(empresa, "OS-2", nuevo.Id, cambio);

        var reportes = await AbrirTodas(empresa);

        Assert.Equal(new[] { medicos[0].Id, hastaElCambio.Id }.Order(), MedicosDe(reportes["OS-1"]));
        Assert.Equal(new[] { medicos[0].Id, nuevo.Id }.Order(), MedicosDe(reportes["OS-2"]));
        Assert.Equal("OS-1", Assert.Single(await AbrirTodas(empresa, Pasado.Anterior)).Key);
    }
}

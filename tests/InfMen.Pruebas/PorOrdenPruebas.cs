using System.Net;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;

namespace InfMen.Pruebas;

/// <summary>Cada orden de servicio tiene su reporte del mes. Los médicos son de la empresa: llenan en todas sus órdenes, o solo en las que se les elijan.</summary>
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

    [Fact]
    public async Task Quien_atiende_solo_algunas_ordenes_llena_solo_en_esas_y_no_recibe_las_que_se_agreguen()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", medicos[0].Id, Inicio);
        var soloUna = await Contratar(empresa, Inicio, null, "OS-2");
        await Ordenar(empresa, "OS-3", medicos[0].Id, Inicio);

        var reportes = await AbrirTodas(empresa);

        Assert.Equal([medicos[0].Id], MedicosDe(reportes["OS-1"]));
        Assert.Equal(new[] { medicos[0].Id, soloUna.Id }.Order(), MedicosDe(reportes["OS-2"]));
        Assert.Equal([medicos[0].Id], MedicosDe(reportes["OS-3"]));
    }

    [Fact]
    public async Task Un_medico_no_ve_los_reportes_de_las_ordenes_que_no_atiende()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", medicos[0].Id, Inicio);
        await Ordenar(empresa, "OS-3", medicos[0].Id, Inicio);
        var reportes = await AbrirTodas(empresa);
        // Llega con el mes ya abierto, así que todavía no tiene entregas: solo cuenta su asignación.
        var soloUna = await Contratar(empresa, Inicio, null, "OS-2");
        var deDos = await Contratar(empresa, Inicio, null, "OS-2", "OS-3");
        var deTodas = await Contratar(empresa, Inicio);
        async Task<string[]> Ve(Medico medico)
        {
            var vistas = new List<string>();
            foreach (var (numero, reporte) in reportes.OrderBy(r => r.Key))
            {
                var estado = (await medico.Cliente.GetAsync($"/api/reportes/{reporte.Id}")).StatusCode;
                if (estado == HttpStatusCode.OK) vistas.Add(numero);
                else Assert.Equal(HttpStatusCode.NotFound, estado);
            }
            return [.. vistas];
        }

        Assert.Equal(["OS-2"], await Ve(soloUna));
        Assert.Equal(["OS-2", "OS-3"], await Ve(deDos));
        Assert.Equal(["OS-1", "OS-2", "OS-3"], await Ve(deTodas));
    }

    [Fact]
    public async Task Una_orden_sin_titular_no_abre_su_mes_hasta_que_se_elige()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", null, Inicio);

        var tablero = await Abrir();
        Assert.Equal("OS-1", Assert.Single(tablero.Reportes, r => r.Empresa.Id == empresa).OrdenNumero);
        var espera = Assert.Single(tablero.SinReporte, e => e.Id == empresa);
        Assert.Equal(("OS-2", QueFalta.Titular), (espera.OrdenNumero, espera.Falta));
        Assert.Contains("médico titular", espera.Motivo);

        await Nombrar(empresa, "OS-2", medicos[0].Id);
        Assert.Equal(medicos[0].Id, TitularDe((await AbrirTodas(empresa))["OS-2"]));
    }

    [Fact]
    public async Task Quitar_al_titular_de_la_orden_no_cambia_el_mes_ya_abierto()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa);
        await Nombrar(empresa, "OS-1", null);
        await Contratar(empresa, Inicio);

        var reporte = (await AbrirTodas(empresa))["OS-1"];

        Assert.Equal(medicos[0].Id, TitularDe(reporte));
        Assert.Equal(2, reporte.Entregas.Count);
    }

    // --- Lo que se ve de cada orden

    [Fact]
    public async Task El_tablero_muestra_cada_orden_y_dice_cuales_faltan_abrir()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-0", medicos[0].Id, Inicio);
        await Abrir();
        await Ordenar(empresa, "OS-3", medicos[0].Id, Inicio);
        await Ordenar(empresa, "OS-2", medicos[0].Id, Inicio);

        var tablero = await (await Supervisor.GetAsync("/api/reportes")).Leer<Tablero>();

        Assert.Equal(["OS-0", "OS-1"], tablero.Reportes.Where(r => r.Empresa.Id == empresa).Select(r => r.OrdenNumero));
        Assert.Equal([("OS-2", QueFalta.Abrir), ("OS-3", QueFalta.Abrir)], tablero.SinReporte.Where(e => e.Id == empresa).Select(e => (e.OrdenNumero, e.Falta)));
    }

    [Fact]
    public async Task Una_empresa_con_reporte_no_sale_como_sin_orden_aunque_luego_cambien_sus_fechas()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa);
        await Terminar(empresa, medicos[0].Id, Pasado.Primero.AddDays(-1));

        Assert.DoesNotContain((await (await Supervisor.GetAsync("/api/reportes")).Leer<Tablero>()).SinReporte, e => e.Id == empresa);
    }

    [Fact]
    public async Task El_medico_ve_una_entrega_por_orden_y_las_distingue_por_su_numero()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-0", medicos[0].Id, Inicio);
        await AbrirTodas(empresa);

        var mias = await (await medicos[0].Cliente.GetAsync($"/api/entregas?mes={Pasado}")).Leer<List<EntregaResumen>>();

        Assert.Equal(["OS-0", "OS-1"], mias.Select(e => e.OrdenNumero));
        Assert.Equal("OS-0", (await MiEntrega(medicos[0], orden: "OS-0")).OrdenNumero);
    }

    // --- El mes anterior

    private static long? Anterior(EntregaDetalle entrega) => entrega.Valores.Single(v => v.Codigo == "0.2").MesAnterior;

    [Fact]
    public async Task El_mes_anterior_es_el_de_la_misma_orden()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", medicos[0].Id, Inicio);
        await Ordenar(empresa, "OS-3", medicos[0].Id, Pasado.Primero);
        await AbrirTodas(empresa, Pasado.Anterior);
        await EntregarDe("OS-1", medicos[0], Pasado.Anterior, ("0.2", 80));
        await EntregarDe("OS-2", medicos[0], Pasado.Anterior, ("0.2", 50));
        await AbrirTodas(empresa);

        Assert.Equal(80, Anterior(await MiEntrega(medicos[0], orden: "OS-1")));
        Assert.Equal(50, Anterior(await MiEntrega(medicos[0], orden: "OS-2")));
        Assert.Null(Anterior(await MiEntrega(medicos[0], orden: "OS-3")));
    }

    [Fact]
    public async Task Una_orden_renovada_se_compara_con_la_que_termino_ese_dia()
    {
        var (empresa, medicos) = await Preparar();
        await Terminar(empresa, medicos[0].Id, Pasado.Primero);
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Primero);
        await Ordenar(empresa, "OTRA-SEDE", medicos[0].Id, Inicio);
        await AbrirTodas(empresa, Pasado.Anterior);
        await EntregarDe("OS-1", medicos[0], Pasado.Anterior, ("0.2", 80));
        await EntregarDe("OTRA-SEDE", medicos[0], Pasado.Anterior, ("0.2", 50));
        await AbrirTodas(empresa);

        Assert.Equal(80, Anterior(await MiEntrega(medicos[0], orden: "OS-2")));
    }

    [Fact]
    public async Task Una_orden_nueva_no_se_compara_con_una_que_siguio_despues()
    {
        var (empresa, medicos) = await Preparar();
        await Terminar(empresa, medicos[0].Id, Pasado.Primero.AddDays(1));
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Primero);
        await AbrirTodas(empresa, Pasado.Anterior);
        await EntregarDe("OS-1", medicos[0], Pasado.Anterior, ("0.2", 80));
        await AbrirTodas(empresa);

        Assert.Null(Anterior(await MiEntrega(medicos[0], orden: "OS-2")));
    }

    [Fact]
    public async Task Si_terminaron_dos_ordenes_no_se_adivina_cual_se_renovo()
    {
        var (empresa, medicos) = await Preparar();
        var fin = Pasado.Primero.AddDays(-1);
        await Terminar(empresa, medicos[0].Id, fin);
        await Ordenar(empresa, "OTRA-SEDE", medicos[0].Id, Inicio, fin);
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Primero);
        await AbrirTodas(empresa, Pasado.Anterior);
        await EntregarDe("OS-1", medicos[0], Pasado.Anterior, ("0.2", 80));
        await AbrirTodas(empresa);

        Assert.Null(Anterior(await MiEntrega(medicos[0])));
    }

    // --- La suma de la empresa

    private async Task<ReporteDeEmpresa> Sumar(int empresa, string consulta = "") =>
        await (await Supervisor.GetAsync($"/api/reportes/empresa/{empresa}{consulta}")).Leer<ReporteDeEmpresa>();

    private static LineaDeEmpresaDto Linea(ReporteDeEmpresa suma, string codigo) => suma.Indicadores.Single(i => i.Codigo == codigo);

    [Fact]
    public async Task La_empresa_suma_sus_ordenes_porque_cada_una_tiene_otros_trabajadores()
    {
        var (empresa, medicos) = await Preparar(2);
        await Ordenar(empresa, "OS-0", medicos[1].Id, Inicio);
        var reportes = await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], null, ("0.2", 80), ("4.1", 20), ("1.1.1", 3));
        await EntregarDe("OS-1", medicos[1], null, ("1.1.1", 4));
        await EntregarDe("OS-0", medicos[1], null, ("0.2", 120), ("4.1", 10), ("1.1.1", 5));
        await (await Cerrar(reportes["OS-1"].Id)).Leer<ReporteDetalle>();

        var suma = await Sumar(empresa);

        Assert.Equal((empresa, "Empresa", Pasado.ToString()), (suma.Empresa.Id, suma.Empresa.RazonSocial, suma.Mes));
        Assert.Equal([("OS-0", EstadoReporte.Abierto, true), ("OS-1", EstadoReporte.Cerrado, true)], suma.Ordenes.Select(o => (o.Numero, o.Estado, o.AlCierre)));
        Assert.Equal(71, suma.Indicadores.Count);
        Assert.Equal((200, 12), (Linea(suma, "0.2").Total, Linea(suma, "1.1.1").Total));
        Assert.Equal([(reportes["OS-0"].Id, 5), (reportes["OS-1"].Id, 7)], Linea(suma, "1.1.1").Partes.Select(p => (p.ReporteId, p.Cantidad)));
        Assert.Equal(15, suma.Calculados.Single(c => c.Nombre == "Trabajadores con sobrepeso").Valor);
    }

    [Fact]
    public async Task Lo_que_se_cuenta_al_cierre_del_mes_no_suma_la_orden_que_ya_termino()
    {
        var (empresa, medicos) = await Preparar();
        await Terminar(empresa, medicos[0].Id, Pasado.Ultimo.AddDays(-1));
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Ultimo);
        await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], null, ("0.2", 80), ("1.1.1", 3));
        await EntregarDe("OS-2", medicos[0], null, ("0.2", 82), ("1.1.1", 1));

        var suma = await Sumar(empresa, $"?mes={Pasado}");

        Assert.Equal([("OS-1", false), ("OS-2", true)], suma.Ordenes.Select(o => (o.Numero, o.AlCierre)));
        Assert.Equal((82, 4), (Linea(suma, "0.2").Total, Linea(suma, "1.1.1").Total));
        Assert.Equal([80, 82], Linea(suma, "0.2").Partes.Select(p => p.Cantidad));
    }

    [Fact]
    public async Task Si_ninguna_orden_llego_al_cierre_vale_lo_que_dejaron()
    {
        var (empresa, medicos) = await Preparar();
        await Terminar(empresa, medicos[0].Id, Pasado.Primero);
        await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], null, ("0.2", 80));

        var suma = await Sumar(empresa);

        Assert.Equal((80, true), (Linea(suma, "0.2").Total, suma.Ordenes.Single().AlCierre));
    }

    [Fact]
    public async Task Lo_que_nadie_lleno_queda_vacio_en_la_suma()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirTodas(empresa);

        var suma = await Sumar(empresa);

        Assert.All(suma.Indicadores, i => Assert.Null(i.Total));
        Assert.All(suma.Indicadores, i => Assert.Empty(i.Partes));
    }

    [Fact]
    public async Task La_suma_de_la_empresa_es_para_supervision_y_pide_un_mes_con_reportes()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirTodas(empresa);

        await medicos[0].Cliente.GetAsync($"/api/reportes/empresa/{empresa}").Rechaza(HttpStatusCode.Forbidden);
        await Supervisor.GetAsync($"/api/reportes/empresa/{empresa}?mes=ayer").Rechaza(HttpStatusCode.BadRequest, "2026-11");
        await Supervisor.GetAsync($"/api/reportes/empresa/{empresa}?mes=2001-01").Rechaza(HttpStatusCode.NotFound);
        await Supervisor.GetAsync("/api/reportes/empresa/999999").Rechaza(HttpStatusCode.NotFound);
    }
}

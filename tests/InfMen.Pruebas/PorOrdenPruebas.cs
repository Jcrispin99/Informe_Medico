using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Empresas;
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
        Assert.Equal(["sobrepeso", "obesidad", "dislipidemia", "diabetes", "hipertensión", "RC elevado"], suma.Cronicas.Select(c => c.Nombre));
        Assert.Equal(15, suma.Cronicas[0].Valor);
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
    public async Task La_suma_de_la_empresa_es_para_supervision_y_de_una_empresa_que_existe()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirTodas(empresa);

        await medicos[0].Cliente.GetAsync($"/api/reportes/empresa/{empresa}").Rechaza(HttpStatusCode.Forbidden);
        await Supervisor.GetAsync($"/api/reportes/empresa/{empresa}?mes=ayer").Rechaza(HttpStatusCode.BadRequest, "2026-11");
        await Supervisor.GetAsync("/api/reportes/empresa/999999").Rechaza(HttpStatusCode.NotFound);
    }

    // --- El reporte de la empresa, con las órdenes que se elijan

    /// <summary>Tres órdenes a la vez, con 3, 5 y 7 exámenes.</summary>
    private async Task<(int Empresa, Medico Medico, Dictionary<string, int> Ordenes)> TresOrdenes()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", medicos[0].Id, Inicio);
        await Ordenar(empresa, "OS-3", medicos[0].Id, Inicio);
        await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], null, ("0.2", 100), ("1.1.1", 3), ("1.3.2", 4), ("1.3.3", 0), ("6.1", 10), ("4.1", 50));
        await EntregarDe("OS-2", medicos[0], null, ("0.2", 200), ("1.1.2", 5), ("6.2", 20));
        await EntregarDe("OS-3", medicos[0], null, ("0.2", 300), ("1.2.3", 7), ("6.6", 9));
        return (empresa, medicos[0], (await VerEmpresa(empresa)).Ordenes.ToDictionary(o => o.Numero, o => o.Id));
    }

    [Fact]
    public async Task Sin_elegir_ordenes_el_reporte_de_la_empresa_las_suma_todas()
    {
        var (empresa, _, ordenes) = await TresOrdenes();

        var suma = await Sumar(empresa);

        Assert.Equal([("OS-1", true, 3), ("OS-2", true, 5), ("OS-3", true, 7)], suma.Ordenes.Select(o => (o.Numero, o.Elegida, o.Examenes!.Value)));
        Assert.Equal(ordenes.Values, suma.Ordenes.Select(o => o.Id));
        Assert.Equal(new Cifras(600, 15, 30, 4, 0), suma.Cifras);
        Assert.Equal([new Resultado("Preocupacionales", 3, 5, 0), new Resultado("Anuales", 0, 0, 7)], suma.Resultados);
        Assert.Equal((15, 15), (suma.Meses[^1].Total, suma.Meses[^1].Elegidos));
        Assert.Empty(suma.SinReporte);
    }

    [Fact]
    public async Task Al_elegir_ordenes_se_suman_solo_esas_y_las_demas_se_siguen_viendo()
    {
        var (empresa, _, ordenes) = await TresOrdenes();

        var suma = await Sumar(empresa, $"?ordenes={ordenes["OS-1"]}&ordenes={ordenes["OS-3"]}");

        Assert.Equal([("OS-1", true, 3), ("OS-2", false, 5), ("OS-3", true, 7)], suma.Ordenes.Select(o => (o.Numero, o.Elegida, o.Examenes!.Value)));
        Assert.Equal(new Cifras(400, 10, 10, 4, 0), suma.Cifras);
        Assert.Equal([new Resultado("Preocupacionales", 3, 0, 0), new Resultado("Anuales", 0, 0, 7)], suma.Resultados);
        Assert.Equal(400, Linea(suma, "0.2").Total);
        Assert.Equal([100, 300], Linea(suma, "0.2").Partes.Select(p => p.Cantidad));
        Assert.Equal(12.5m, suma.Cronicas[0].Valor);
        Assert.Equal((15, 10), (suma.Meses[^1].Total, suma.Meses[^1].Elegidos));
    }

    [Fact]
    public async Task Una_orden_que_no_es_de_ese_mes_no_filtra_nada()
    {
        var (empresa, _, ordenes) = await TresOrdenes();

        Assert.Equal(15, (await Sumar(empresa, "?ordenes=999999")).Cifras.Examenes);
        Assert.Equal(3, (await Sumar(empresa, $"?ordenes=999999&ordenes={ordenes["OS-1"]}")).Cifras.Examenes);
        await Supervisor.GetAsync($"/api/reportes/empresa/{empresa}?ordenes=OS-1").Rechaza(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task El_mes_anterior_y_los_seis_meses_son_de_las_mismas_ordenes()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", medicos[0].Id, Inicio);
        await AbrirTodas(empresa, Pasado.Anterior);
        await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], Pasado.Anterior, ("0.2", 90), ("1.1.1", 1));
        await EntregarDe("OS-2", medicos[0], Pasado.Anterior, ("0.2", 60), ("1.1.1", 2));
        await EntregarDe("OS-1", medicos[0], null, ("0.2", 95), ("1.1.1", 4));
        await EntregarDe("OS-2", medicos[0], null, ("0.2", 65), ("1.1.1", 8));
        var una = (await VerEmpresa(empresa)).Ordenes.Single(o => o.Numero == "OS-2").Id;

        var (todas, elegida) = (await Sumar(empresa), await Sumar(empresa, $"?ordenes={una}"));

        Assert.Equal((150, 3, 160, 12), (todas.Anterior.Trabajadores, todas.Anterior.Examenes, todas.Cifras.Trabajadores, todas.Cifras.Examenes));
        Assert.Equal((60, 2, 65, 8), (elegida.Anterior.Trabajadores, elegida.Anterior.Examenes, elegida.Cifras.Trabajadores, elegida.Cifras.Examenes));
        Assert.Equal([Pasado.Anterior.ToString(), Pasado.ToString()], elegida.Meses.TakeLast(2).Select(m => m.Mes));
        Assert.Equal([(null, null), (3, 2), (12, 8)], elegida.Meses.TakeLast(3).Select(m => (m.Total, m.Elegidos)));
        Assert.Equal(6, elegida.Meses.Count);
    }

    [Fact]
    public async Task Si_en_el_mes_solo_estan_las_elegidas_son_todas()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Primero);
        await AbrirTodas(empresa, Pasado.Anterior);
        await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], Pasado.Anterior, ("1.1.1", 4));
        await EntregarDe("OS-2", medicos[0], null, ("1.1.1", 8));
        var nueva = (await VerEmpresa(empresa)).Ordenes.Single(o => o.Numero == "OS-2").Id;

        Assert.Equal((null, 8), ((await Sumar(empresa, $"?ordenes={nueva}")).Anterior.Examenes, (await Sumar(empresa, $"?ordenes={nueva}")).Cifras.Examenes));
        var todas = string.Join('&', (await VerEmpresa(empresa)).Ordenes.Select(o => $"ordenes={o.Id}"));
        Assert.Equal(4, (await Sumar(empresa, $"?{todas}")).Anterior.Examenes);
        Assert.Equal((4, 4), (await Sumar(empresa, $"?mes={Pasado.Anterior}&{todas}")).Meses.Select(m => (m.Total, m.Elegidos)).Last());
    }

    [Fact]
    public async Task Al_elegir_solo_una_orden_que_ya_termino_vale_lo_que_dejo()
    {
        var (empresa, medicos) = await Preparar();
        await Terminar(empresa, medicos[0].Id, Pasado.Ultimo.AddDays(-1));
        await Ordenar(empresa, "OS-2", medicos[0].Id, Pasado.Ultimo);
        await AbrirTodas(empresa);
        await EntregarDe("OS-1", medicos[0], null, ("0.2", 80));
        await EntregarDe("OS-2", medicos[0], null, ("0.2", 82));
        var terminada = (await VerEmpresa(empresa)).Ordenes.Single(o => o.Numero == "OS-1").Id;

        Assert.Equal(82, (await Sumar(empresa)).Cifras.Trabajadores);
        Assert.Equal(80, (await Sumar(empresa, $"?ordenes={terminada}")).Cifras.Trabajadores);
    }

    [Fact]
    public async Task Un_mes_sin_reportes_se_puede_mirar_y_dice_que_le_falta_a_cada_orden()
    {
        var (empresa, medicos) = await Preparar();
        await Ordenar(empresa, "OS-2", null, Inicio);

        var sinAbrir = await Sumar(empresa);
        var sinOrden = await Sumar(empresa, "?mes=2001-01");
        await AbrirTodas(empresa);
        var abierto = await Sumar(empresa);

        Assert.Equal([("OS-1", QueFalta.Abrir), ("OS-2", QueFalta.Titular)], sinAbrir.SinReporte.Select(s => (s.OrdenNumero!, s.Falta)));
        Assert.Empty(sinAbrir.Ordenes);
        Assert.Equal(new Cifras(null, null, null, null, null), sinAbrir.Cifras);
        Assert.Equal((null, QueFalta.Orden), (sinOrden.SinReporte.Single().OrdenNumero, sinOrden.SinReporte.Single().Falta));
        Assert.Equal(["OS-2"], abierto.SinReporte.Select(s => s.OrdenNumero));
        Assert.Equal((null, null), (abierto.Cifras.Examenes, abierto.Ordenes.Single().Examenes));
    }

    [Fact]
    public async Task A_una_empresa_desactivada_no_se_le_pide_nada()
    {
        var (empresa, _) = await Preparar();
        var datos = await VerEmpresa(empresa);
        await (await Admin.PutAsJsonAsync($"/api/empresas/{empresa}", new EmpresaDatos(datos.Ruc, datos.RazonSocial, Activa: false))).Leer<EmpresaDetalle>();

        Assert.Empty((await Sumar(empresa)).SinReporte);
    }
}

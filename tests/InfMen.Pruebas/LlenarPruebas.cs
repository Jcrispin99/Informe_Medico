using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Catalogo;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;

namespace InfMen.Pruebas;

public sealed class LlenarPruebas(ApiDePrueba api) : CicloDelMes(api)
{
    // --- Llenar

    [Fact]
    public async Task Lo_de_cada_medico_se_suma_y_lo_de_la_empresa_no()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = await AbrirPara(empresa);
        var (ana, luis) = (medicos[0], medicos[1]);

        await (await Guardar(ana, (await MiEntrega(ana)).Id, ("1.1.1", 10), ("0.2", 200))).Leer<EntregaDetalle>();
        await (await Guardar(luis, (await MiEntrega(luis)).Id, ("1.1.1", 15))).Leer<EntregaDetalle>();

        var lineas = (await Ver(reporte.Id)).Indicadores.ToDictionary(i => i.Codigo);
        Assert.Equal(71, lineas.Count);
        Assert.Equal(25, lineas["1.1.1"].Total);
        Assert.Equal([10, 15], lineas["1.1.1"].Partes.Select(p => p.Cantidad).Order());
        Assert.Equal(200, lineas["0.2"].Total);
        Assert.Null(lineas["1.1.2"].Total);
    }

    [Fact]
    public async Task Quien_no_es_titular_no_ve_ni_llena_los_datos_de_la_empresa()
    {
        var (empresa, medicos) = await Preparar(2);
        await AbrirPara(empresa);
        var (suya, deTitular) = (await MiEntrega(medicos[1]), await MiEntrega(medicos[0]));

        Assert.Equal((41, 71), (suya.Valores.Count, deTitular.Valores.Count));
        Assert.DoesNotContain(suya.Valores, v => v.Codigo == "0.2");
        var catalogo = await (await Admin.GetAsync("/api/catalogo")).Leer<List<SeccionDto>>();
        Assert.Equal(catalogo.SelectMany(s => s.Indicadores).Select(i => i.Codigo), deTitular.Valores.Select(v => v.Codigo));
        await Guardar(medicos[1], suya.Id, ("0.2", 200)).Rechaza(HttpStatusCode.BadRequest, "0.2");
        await Guardar(medicos[1], suya.Id, ("9.9", 1)).Rechaza(HttpStatusCode.BadRequest, "9.9");
    }

    [Fact]
    public async Task Solo_se_aceptan_enteros_desde_cero()
    {
        var (ana, id, _) = await UnaEntregaAbierta();

        await Guardar(ana, id, ("1.1.1", -1)).Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await Guardar(ana, id, ("1.1.1", 1_000_001)).Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await ana.Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new { valores = new[] { new { codigo = "1.1.1", cantidad = 2.5 } } }).Rechaza(HttpStatusCode.BadRequest, "formato");
        await (await Guardar(ana, id, ("1.1.1", 0), ("1.1.2", 1_000_000))).Leer<EntregaDetalle>();
    }

    [Fact]
    public async Task Un_guardado_no_trae_dos_veces_el_mismo_indicador_ni_lineas_vacias()
    {
        var (ana, id, _) = await UnaEntregaAbierta();
        await Guardar(ana, id, ("1.1.1", 1));

        await Guardar(ana, id, ("1.1.1", null), ("1.1.1", 5)).Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await ana.Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new { valores = new object?[] { null } }).Rechaza(HttpStatusCode.BadRequest, "indicador");
        await ana.Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new { }).Rechaza(HttpStatusCode.BadRequest, "valores");
        Assert.Equal(1, (await MiEntrega(ana)).Valores.Single(v => v.Codigo == "1.1.1").Cantidad);
    }

    [Fact]
    public async Task Sin_mes_lista_lo_que_me_falta_enviar_de_cualquier_mes()
    {
        var (empresa, medicos) = await Preparar(2);
        var viejo = await AbrirPara(empresa, Pasado.Anterior);
        await AbrirPara(empresa);
        var enviada = await Entregar(medicos[0], Pasado.Anterior);

        Assert.Equal([Pasado.ToString()], await Pendientes(medicos[0]));
        Assert.Equal([Pasado.Anterior.ToString(), Pasado.ToString()], await Pendientes(medicos[1]));
        await Devolver(viejo.Id, enviada.Id, "Revisa");
        await Retirar(viejo.Id, viejo.Entregas.Single(e => !e.EsTitular).Id, "Vacaciones");
        Assert.Equal([Pasado.Anterior.ToString(), Pasado.ToString()], await Pendientes(medicos[0]));
        Assert.Equal([Pasado.ToString()], await Pendientes(medicos[1]));

        static async Task<IEnumerable<string>> Pendientes(Medico medico) =>
            (await (await medico.Cliente.GetAsync("/api/entregas")).Leer<List<EntregaResumen>>()).Select(e => e.Mes);
    }

    [Fact]
    public async Task Vacio_y_cero_son_distintos()
    {
        var (ana, id, _) = await UnaEntregaAbierta();

        var conCero = await (await Guardar(ana, id, ("1.1.1", 0), ("1.1.2", 3))).Leer<EntregaDetalle>();
        Assert.Equal((0, null), (conCero.Valores.Single(v => v.Codigo == "1.1.1").Cantidad, conCero.Valores.Single(v => v.Codigo == "1.1.3").Cantidad));
        Assert.Equal((2, 71), (conCero.Llenos, conCero.Total));

        var borrado = await (await Guardar(ana, id, ("1.1.2", null))).Leer<EntregaDetalle>();
        Assert.Null(borrado.Valores.Single(v => v.Codigo == "1.1.2").Cantidad);
        Assert.Equal(1, (await MiEntrega(ana)).Llenos);
    }

    [Fact]
    public async Task Sin_actividad_pone_cero_solo_en_lo_vacio_de_la_seccion()
    {
        var (ana, id, _) = await UnaEntregaAbierta();
        await Guardar(ana, id, ("5.4", 7));

        var seccion = await (await SinActividad(ana, id, 5)).Leer<EntregaDetalle>();
        Assert.Equal(10, seccion.Llenos);
        Assert.Equal((7, 0), (seccion.Valores.Single(v => v.Codigo == "5.4").Cantidad, seccion.Valores.Single(v => v.Codigo == "5.10").Cantidad));
        await SinActividad(ana, id, 99).Rechaza(HttpStatusCode.BadRequest, "sección");

        Assert.Equal(71, (await (await SinActividad(ana, id)).Leer<EntregaDetalle>()).Llenos);
    }

    [Fact]
    public async Task Los_indicadores_que_piden_detalle_no_se_envian_sin_el()
    {
        var (ana, id, reporte) = await UnaEntregaAbierta();
        Task<HttpResponseMessage> Poner(string codigo, int? cantidad, string? detalle) =>
            ana.Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new ValoresDatos([new ValorNuevo(codigo, cantidad, detalle)]));

        await SinActividad(ana, id);
        await Guardar(ana, id, ("5.10", 2));
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "5.10");
        await Poner("1.1.1", 1, "algo").Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await Poner("5.10", null, "algo").Rechaza(HttpStatusCode.BadRequest, "cantidad");
        await Poner("5.10", 2, new string('x', 501)).Rechaza(HttpStatusCode.BadRequest, "el detalle de 5.10 admite hasta 500");

        await (await Poner("5.10", 2, " Manejo defensivo ")).Leer<EntregaDetalle>();
        await (await Enviar(ana, id)).Leer<EntregaDetalle>();
        Assert.Equal("Manejo defensivo", (await Ver(reporte)).Indicadores.Single(i => i.Codigo == "5.10").Partes.Single().Detalle);
    }

    [Fact]
    public async Task Muestra_el_valor_del_mes_anterior_junto_a_cada_campo()
    {
        var (empresa, medicos) = await Preparar(2);
        await AbrirPara(empresa, Pasado.Anterior);
        await Guardar(medicos[0], (await MiEntrega(medicos[0], Pasado.Anterior)).Id, ("1.1.1", 4), ("0.2", 90));
        await Guardar(medicos[1], (await MiEntrega(medicos[1], Pasado.Anterior)).Id, ("1.1.1", 6));
        await AbrirPara(empresa);

        var (ana, luis) = (await MiEntrega(medicos[0]), await MiEntrega(medicos[1]));

        Assert.Equal((4, 90, null), (Anterior(ana, "1.1.1"), Anterior(ana, "0.2"), Anterior(ana, "1.1.2")));
        Assert.Equal(6, Anterior(luis, "1.1.1"));

        await CambiarTitular((await AbrirPara(empresa)).Id, medicos[1].Id, "Ana renunció");
        Assert.Equal((6, 90), (Anterior(await MiEntrega(medicos[1]), "1.1.1"), Anterior(await MiEntrega(medicos[1]), "0.2")));
        static long? Anterior(EntregaDetalle entrega, string codigo) => entrega.Valores.Single(v => v.Codigo == codigo).MesAnterior;
    }

    [Fact]
    public async Task Un_medico_con_dos_empresas_ve_sus_entregas_por_nombre_de_empresa()
    {
        var (zeta, medicos) = await Preparar(nombre: "Zeta");
        var (alfa, _) = await Preparar(nombre: "Alfa");
        await Asignar(alfa, medicos[0].Id, Inicio);
        await Abrir();

        var mias = await (await medicos[0].Cliente.GetAsync("/api/entregas")).Leer<List<EntregaResumen>>();

        Assert.Equal([(alfa, "Alfa", false), (zeta, "Zeta", true)], mias.Select(e => (e.Empresa.Id, e.Empresa.RazonSocial, e.EsTitular)));
    }

    [Fact]
    public async Task Un_medico_no_llega_a_la_entrega_de_otro()
    {
        var (empresa, medicos) = await Preparar(2);
        await AbrirPara(empresa);
        var ajena = (await MiEntrega(medicos[0])).Id;

        await medicos[1].Cliente.GetAsync($"/api/entregas/{ajena}").Rechaza(HttpStatusCode.NotFound);
        await Guardar(medicos[1], ajena, ("1.1.1", 1)).Rechaza(HttpStatusCode.NotFound);
        await SinActividad(medicos[1], ajena).Rechaza(HttpStatusCode.NotFound);
        await Enviar(medicos[1], ajena).Rechaza(HttpStatusCode.NotFound);
        await Supervisor.GetAsync($"/api/entregas/{ajena}").Rechaza(HttpStatusCode.NotFound);
        await Guardar(new Medico(0, Supervisor), ajena, ("1.1.1", 1)).Rechaza(HttpStatusCode.NotFound);
        await Enviar(new Medico(0, Supervisor), ajena).Rechaza(HttpStatusCode.NotFound);
    }

    // --- El administrador, por un médico

    /// <summary>El administrador, en el lugar de un médico.</summary>
    private Medico PorUnMedico => new(0, Admin);

    private async Task<List<MovimientoDto>> LoDelAdministrador(int reporte) =>
        [.. (await Historial(reporte)).Where(m => m.Quien == ApiDePrueba.Admin.Nombre)];

    [Fact]
    public async Task El_administrador_llena_y_envia_por_un_medico_y_todo_queda_a_su_nombre()
    {
        var (ana, id, reporte) = await UnaEntregaAbierta();
        await (await Guardar(ana, id, ("1.1.1", 10))).Leer<EntregaDetalle>();

        var vista = await (await Admin.GetAsync($"/api/entregas/{id}")).Leer<EntregaDetalle>();
        Assert.Equal(("Persona de prueba", EstadoEntrega.Borrador, 1, 71), (vista.Medico, vista.Estado, vista.Llenos, vista.Total));
        await (await Guardar(PorUnMedico, id, ("1.1.1", 12), ("1.1.2", 3))).Leer<EntregaDetalle>();
        await (await SinActividad(PorUnMedico, id)).Leer<EntregaDetalle>();
        await (await Enviar(PorUnMedico, id)).Leer<EntregaDetalle>();

        var suyos = await LoDelAdministrador(reporte);
        Assert.All(suyos, m => Assert.Equal("Persona de prueba", m.Medico));
        Assert.Equal(
            [(Accion.ValorCambiado, "1.1.1", "10", "12"), (Accion.ValorCambiado, "1.1.2", null, "3")],
            suyos.Take(2).Select(m => (m.Accion, m.Codigo!, m.Antes, m.Despues!)));
        Assert.Equal(69, suyos.Skip(2).Count(m => (m.Accion, m.Antes, m.Despues) == (Accion.ValorCambiado, null, "0")));
        Assert.Equal((72, Accion.Enviada), (suyos.Count, suyos[^1].Accion));
        // Lo que escribió ella en su primer borrador sigue sin anotarse.
        Assert.Equal(72 + 1, (await Historial(reporte)).Count);
        Assert.Equal(EstadoEntrega.Enviada, (await MiEntrega(ana)).Estado);
        Assert.Equal(12, (await Ver(reporte)).Indicadores.Single(i => i.Codigo == "1.1.1").Total);
    }

    [Fact]
    public async Task El_administrador_corrige_lo_ya_enviado_despues_de_devolverlo()
    {
        var (ana, id, reporte) = await UnaEntregaAbierta();
        await Entregar(ana, null, ("1.1.1", 10));

        await Guardar(PorUnMedico, id, ("1.1.1", 12)).Rechaza(HttpStatusCode.BadRequest, "primero hay que devolverla");
        await (await Devolver(reporte, id, "Lo corrige administración")).Leer<ReporteDetalle>();
        await (await Guardar(PorUnMedico, id, ("1.1.1", 12))).Leer<EntregaDetalle>();
        await (await Enviar(PorUnMedico, id)).Leer<EntregaDetalle>();

        Assert.Equal(
            [(Accion.ValorCambiado, "10", "12"), (Accion.Enviada, null, null)],
            (await LoDelAdministrador(reporte)).Select(m => (m.Accion, m.Antes, m.Despues)));
    }

    [Fact]
    public async Task El_administrador_no_llena_por_un_medico_retirado()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        var id = (await MiEntrega(medicos[1])).Id;
        await (await Retirar(reporte, id, "De vacaciones")).Leer<ReporteDetalle>();

        await Admin.GetAsync($"/api/entregas/{id}").Rechaza(HttpStatusCode.NotFound);
        await Guardar(PorUnMedico, id, ("1.1.1", 1)).Rechaza(HttpStatusCode.NotFound);
    }

    // --- Enviar

    [Fact]
    public async Task No_se_envia_con_vacios_y_enviada_ya_no_se_toca()
    {
        var (ana, id, reporte) = await UnaEntregaAbierta();

        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "Faltan 71 indicadores: 0.1, 0.2, 1.1.1, 1.1.2, 1.1.3, 1.2.1, 1.2.2, 1.2.3, 1.3.1, 1.3.2…");
        await SinActividad(ana, id);
        await (await Guardar(ana, id, [.. Enumerable.Range(1, 10).Select(n => ($"5.{n}", (int?)null))])).Leer<EntregaDetalle>();
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "Faltan 10 indicadores: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 5.8, 5.9, 5.10.");
        await SinActividad(ana, id);
        await Guardar(ana, id, ("1.1.1", null), ("10.8", null));
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "Faltan 2 indicadores: 1.1.1, 10.8.");
        await Guardar(ana, id, ("10.8", 0));
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "Falta 1 indicador: 1.1.1.");
        await Guardar(ana, id, ("1.1.1", 0), ("10.8", 0));
        var enviada = await (await Enviar(ana, id)).Leer<EntregaDetalle>();

        Assert.Equal(EstadoEntrega.Enviada, enviada.Estado);
        await Guardar(ana, id, ("1.1.1", 5)).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        await SinActividad(ana, id).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        var despues = await Ver(reporte);
        Assert.Equal(EstadoReporte.EnRevision, despues.Estado);
        Assert.NotNull(despues.Entregas.Single().EnviadaEl);
    }

    [Fact]
    public async Task Lo_que_no_cuadra_se_envia_solo_con_una_explicacion_que_ve_el_supervisor()
    {
        var (ana, id, reporte) = await UnaEntregaAbierta();
        await SinActividad(ana, id);

        var conAviso = await (await Guardar(ana, id, ("1.3.2", 3))).Leer<EntregaDetalle>();
        Assert.Equal(("A1", "1.3.2"), (conAviso.Avisos.Single().Regla, conAviso.Avisos.Single().Codigos.Single()));
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "A1");
        await Enviar(ana, id, ("A1", " ")).Rechaza(HttpStatusCode.BadRequest, "A1");
        await Enviar(ana, id, ("A1", new string('x', 501))).Rechaza(HttpStatusCode.BadRequest, "la explicación de A1 admite hasta 500");
        await Enviar(ana, id, ("A1", "Se citó a cesados de octubre"), ("A7", "No viene al caso")).ContinueWith(r => r.Result.Leer<EntregaDetalle>()).Unwrap();

        var aviso = (await Ver(reporte)).Avisos.Single();
        Assert.Equal(("A1", "1.3.2"), (aviso.Regla, aviso.Codigos.Single()));
        Assert.Equal(("Persona de prueba", "Se citó a cesados de octubre"), aviso.Explicaciones.Select(e => (e.Medico, e.Texto)).Single());
        Assert.Equal("Se citó a cesados de octubre", (await MiEntrega(ana)).Avisos.Single().Explicacion);
    }

    [Fact]
    public async Task Al_corregir_una_entrega_solo_quedan_las_explicaciones_que_aun_hacen_falta()
    {
        var (ana, id, reporte) = await UnaEntregaAbierta();
        await SinActividad(ana, id);
        await Guardar(ana, id, ("1.3.2", 3));
        await (await Enviar(ana, id, ("A1", "uno"))).Leer<EntregaDetalle>();
        await Devolver(reporte, id, "Revisa los retiros");
        await Guardar(ana, id, ("1.3.2", 0), ("1.3.3", 2));
        await (await Enviar(ana, id, ("A2", "dos"))).Leer<EntregaDetalle>();
        await Devolver(reporte, id, "Otra vez");

        var conAmbos = await (await Guardar(ana, id, ("1.3.2", 1))).Leer<EntregaDetalle>();
        Assert.Equal([("A1", null), ("A2", "dos")], conAmbos.Avisos.Select(a => (a.Regla, a.Explicacion)));
        await (await Enviar(ana, id, ("A1", "tres"), ("A2", "cuatro"))).Leer<EntregaDetalle>();

        Assert.Equal([("A1", "tres"), ("A2", "cuatro")], (await Ver(reporte)).Avisos.Select(a => (a.Regla, a.Explicaciones.Single().Texto)));
    }

    [Fact]
    public async Task Los_avisos_del_reporte_miran_la_suma_de_todos()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = await AbrirPara(empresa);
        await Entregar(medicos[0], null, ("1.3.1", 3), ("1.3.2", 3), ("1.3.3", 2));
        Assert.Empty((await Ver(reporte.Id)).Avisos);

        await Entregar(medicos[1], null, ("1.3.3", 2));

        Assert.Equal("A2", (await Ver(reporte.Id)).Avisos.Single().Regla);
    }

    [Fact]
    public async Task Avisa_si_el_total_de_trabajadores_cambio_mucho_frente_al_mes_anterior()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa, Pasado.Anterior);
        await Entregar(medicos[0], Pasado.Anterior, ("0.2", 100));
        var reporte = await AbrirPara(empresa);
        var id = (await MiEntrega(medicos[0])).Id;

        Assert.Equal("A9", (await (await Guardar(medicos[0], id, ("0.2", 200))).Leer<EntregaDetalle>()).Avisos.Single().Regla);
        Assert.Equal("A9", (await Ver(reporte.Id)).Avisos.Single().Regla);
    }
}

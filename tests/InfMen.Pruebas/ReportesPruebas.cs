using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Comun;
using InfMen.Api.Empresas;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace InfMen.Pruebas;

public sealed class ReportesPruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>, IAsyncLifetime
{
    private static readonly DateOnly Hoy = new Calendario(TimeProvider.System).Hoy;
    private static readonly DateOnly Inicio = Hoy.AddYears(-2);
    private static readonly Mes Pasado = Mes.De(Hoy).Anterior;
    private HttpClient _admin = null!;
    private HttpClient _supervisor = null!;

    public async Task InitializeAsync()
    {
        _admin = await api.ClienteDe(ApiDePrueba.Admin.Correo);
        _supervisor = (await api.Entrar(Rol.Supervisor)).Cliente;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // --- Ayudas

    private sealed record Medico(int Id, HttpClient Cliente);

    private async Task<(int Empresa, Medico[] Medicos)> Preparar(int medicos = 1)
    {
        var empresa = (await (await _admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), "Empresa"))).Leer<EmpresaDetalle>()).Id;
        var lista = new List<Medico>();
        for (var i = 0; i < medicos; i++) lista.Add(await Contratar(empresa, Inicio));
        await (await _admin.PostAsJsonAsync($"/api/empresas/{empresa}/ordenes", new OrdenDatos("OS-1", Inicio, null, lista[0].Id))).Leer<EmpresaDetalle>();
        return (empresa, [.. lista]);
    }

    private async Task<Medico> Contratar(int empresa, DateOnly desde, DateOnly? hasta = null)
    {
        var (id, cliente) = await api.Entrar(Rol.Medico);
        await (await _admin.PostAsJsonAsync($"/api/empresas/{empresa}/medicos", new AsignacionDatos(id, desde, hasta))).Leer<EmpresaDetalle>();
        return new Medico(id, cliente);
    }

    private async Task<Tablero> Abrir(Mes? mes = null) =>
        await (await _supervisor.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos((mes ?? Pasado).ToString()))).Leer<Tablero>();

    private async Task<ReporteResumen> AbrirPara(int empresa, Mes? mes = null) => (await Abrir(mes)).Reportes.Single(r => r.Empresa.Id == empresa);

    private async Task<ReporteDetalle> Ver(int reporte) => await (await _supervisor.GetAsync($"/api/reportes/{reporte}")).Leer<ReporteDetalle>();

    private static async Task<EntregaDetalle> MiEntrega(Medico medico, Mes? mes = null)
    {
        var mias = await (await medico.Cliente.GetAsync($"/api/entregas?mes={mes ?? Pasado}")).Leer<List<EntregaResumen>>();
        return await (await medico.Cliente.GetAsync($"/api/entregas/{mias.Single().Id}")).Leer<EntregaDetalle>();
    }

    private static Task<HttpResponseMessage> Guardar(Medico medico, int entrega, params (string Codigo, int? Cantidad)[] valores) =>
        medico.Cliente.PutAsJsonAsync($"/api/entregas/{entrega}/valores", new ValoresDatos([.. valores.Select(v => new ValorNuevo(v.Codigo, v.Cantidad, null))]));

    private static Task<HttpResponseMessage> Enviar(Medico medico, int entrega, params (string Regla, string Texto)[] explicaciones) =>
        medico.Cliente.PostAsJsonAsync($"/api/entregas/{entrega}/enviar", new EnviarDatos(explicaciones.ToDictionary(e => e.Regla, e => (string?)e.Texto)));

    private static Task<HttpResponseMessage> SinActividad(Medico medico, int entrega, int? seccion = null) =>
        medico.Cliente.PostAsJsonAsync($"/api/entregas/{entrega}/sin-actividad", new SinActividadDatos(seccion));

    /// <summary>Guarda esos valores, pone en 0 el resto y envía.</summary>
    private static async Task<EntregaDetalle> Entregar(Medico medico, Mes? mes = null, params (string Codigo, int? Cantidad)[] valores)
    {
        var id = (await MiEntrega(medico, mes)).Id;
        await (await Guardar(medico, id, valores)).Leer<EntregaDetalle>();
        await (await SinActividad(medico, id)).Leer<EntregaDetalle>();
        return await (await Enviar(medico, id)).Leer<EntregaDetalle>();
    }

    private Task<HttpResponseMessage> Cerrar(int reporte) => _supervisor.PostAsync($"/api/reportes/{reporte}/cerrar", null);

    private Task<HttpResponseMessage> Reabrir(int reporte, string? motivo) => _supervisor.PostAsJsonAsync($"/api/reportes/{reporte}/reabrir", new MotivoDatos(motivo));

    private Task<HttpResponseMessage> Devolver(int reporte, int entrega, string? motivo) =>
        _supervisor.PostAsJsonAsync($"/api/reportes/{reporte}/entregas/{entrega}/devolver", new MotivoDatos(motivo));

    private Task<HttpResponseMessage> Retirar(int reporte, int entrega, string? motivo) =>
        _supervisor.PostAsJsonAsync($"/api/reportes/{reporte}/entregas/{entrega}/retirar", new MotivoDatos(motivo));

    private Task<HttpResponseMessage> CambiarTitular(int reporte, int medico, string? motivo) =>
        _supervisor.PutAsJsonAsync($"/api/reportes/{reporte}/titular", new TitularDatos(medico, motivo));

    // --- Abrir el mes

    [Fact]
    public async Task Abrir_crea_un_reporte_por_empresa_con_una_entrega_por_medico()
    {
        var (empresa, medicos) = await Preparar(2);

        var reporte = await AbrirPara(empresa);

        Assert.Equal(EstadoReporte.Abierto, reporte.Estado);
        Assert.Equal(medicos.Select(m => m.Id), reporte.Entregas.Select(e => e.Medico.Id).Order());
        Assert.Equal((medicos[0].Id, 71), reporte.Entregas.Where(e => e.EsTitular).Select(e => (e.Medico.Id, e.Total)).Single());
        Assert.Equal((medicos[1].Id, 41), reporte.Entregas.Where(e => !e.EsTitular).Select(e => (e.Medico.Id, e.Total)).Single());
        Assert.All(reporte.Entregas, e => Assert.Equal((EstadoEntrega.Borrador, 0), (e.Estado, e.Llenos)));
    }

    [Fact]
    public async Task Abrir_otra_vez_no_duplica_y_agrega_a_los_medicos_nuevos()
    {
        var (empresa, _) = await Preparar();
        var primero = await AbrirPara(empresa);
        var nuevo = await Contratar(empresa, Pasado.Ultimo);
        await Contratar(empresa, Pasado.Ultimo.AddDays(1));
        await Contratar(empresa, Inicio, Pasado.Primero.AddDays(-1));

        var segundo = await AbrirPara(empresa);

        Assert.Equal(primero.Id, segundo.Id);
        Assert.Equal(2, segundo.Entregas.Count);
        Assert.Contains(segundo.Entregas, e => e.Medico.Id == nuevo.Id);
    }

    [Fact]
    public async Task Las_empresas_sin_orden_o_sin_abrir_se_muestran_con_el_motivo()
    {
        var sinOrden = (await (await _admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), "Sin orden"))).Leer<EmpresaDetalle>()).Id;
        var inactiva = (await (await _admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), "Inactiva"))).Leer<EmpresaDetalle>());
        await _admin.PutAsJsonAsync($"/api/empresas/{inactiva.Id}", new EmpresaDatos(inactiva.Ruc, "Inactiva", Activa: false));
        var tablero = await Abrir();
        var (sinAbrir, _) = await Preparar();

        Assert.Contains("orden de servicio", tablero.SinReporte.Single(e => e.Id == sinOrden).Motivo);
        Assert.DoesNotContain(tablero.SinReporte, e => e.Id == inactiva.Id);
        tablero = await (await _supervisor.GetAsync("/api/reportes")).Leer<Tablero>();
        Assert.Equal((Pasado.ToString(), Pasado.Limite), (tablero.Mes, tablero.Limite));
        Assert.Contains("abrir", tablero.SinReporte.Single(e => e.Id == sinAbrir).Motivo);
        Assert.DoesNotContain(tablero.Reportes, r => r.Empresa.Id == sinAbrir);
    }

    [Fact]
    public async Task No_se_abre_un_mes_futuro_pero_si_el_actual()
    {
        var actual = Mes.De(Hoy);
        var siguiente = Mes.De(actual.Ultimo.AddDays(1));

        await _supervisor.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos(siguiente.ToString())).Rechaza(HttpStatusCode.BadRequest, "todavía no empieza");
        await _supervisor.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos("noviembre")).Rechaza(HttpStatusCode.BadRequest, "2026-11");
        Assert.Equal(actual.ToString(), (await Abrir(actual)).Mes);
    }

    [Fact]
    public async Task Un_medico_desactivado_no_recibe_entrega_salvo_que_sea_el_titular()
    {
        var (empresa, medicos) = await Preparar(2);
        var ids = medicos.Select(m => m.Id).ToArray();
        await api.ConBase(db => db.Usuarios.Where(u => ids.Contains(u.Id)).ExecuteUpdateAsync(c => c.SetProperty(u => u.Activo, false)));

        Assert.Equal(medicos[0].Id, (await AbrirPara(empresa)).Entregas.Single().Medico.Id);
    }

    [Fact]
    public async Task El_reporte_conserva_su_orden_y_su_titular_aunque_la_empresa_cambie()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = await AbrirPara(empresa);
        var orden = (await (await _admin.GetAsync($"/api/empresas/{empresa}")).Leer<EmpresaDetalle>()).Ordenes.Single().Id;

        await (await _admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{orden}", new OrdenDatos("OS-NUEVA", Inicio, null, medicos[1].Id))).Leer<EmpresaDetalle>();
        await Abrir();

        var despues = await Ver(reporte.Id);
        Assert.Equal("OS-1", despues.OrdenNumero);
        Assert.Equal(medicos[0].Id, despues.Entregas.Single(e => e.EsTitular).Medico.Id);
    }

    [Fact]
    public async Task El_sistema_abre_solo_el_mes_anterior()
    {
        var (empresa, _) = await Preparar();
        using var automatica = new AperturaAutomatica(
            api.Services.GetRequiredService<IServiceScopeFactory>(), api.Services.GetRequiredService<Calendario>(), NullLogger<AperturaAutomatica>.Instance);

        await automatica.AbrirMesAnteriorAsync(default);

        var tablero = await (await _supervisor.GetAsync($"/api/reportes?mes={Pasado}")).Leer<Tablero>();
        Assert.Contains(tablero.Reportes, r => r.Empresa.Id == empresa);
    }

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
        await Guardar(medicos[1], suya.Id, ("0.2", 200)).Rechaza(HttpStatusCode.BadRequest, "0.2");
        await Guardar(medicos[1], suya.Id, ("9.9", 1)).Rechaza(HttpStatusCode.BadRequest, "9.9");
    }

    [Fact]
    public async Task Solo_se_aceptan_enteros_desde_cero()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa);
        var id = (await MiEntrega(medicos[0])).Id;

        await Guardar(medicos[0], id, ("1.1.1", -1)).Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await Guardar(medicos[0], id, ("1.1.1", 1_000_001)).Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await medicos[0].Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new { valores = new[] { new { codigo = "1.1.1", cantidad = 2.5 } } }).Rechaza(HttpStatusCode.BadRequest, "formato");
        await (await Guardar(medicos[0], id, ("1.1.1", 0), ("1.1.2", 1_000_000))).Leer<EntregaDetalle>();
    }

    [Fact]
    public async Task Un_guardado_no_trae_dos_veces_el_mismo_indicador_ni_lineas_vacias()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa);
        var id = (await MiEntrega(medicos[0])).Id;
        await Guardar(medicos[0], id, ("1.1.1", 1));

        await Guardar(medicos[0], id, ("1.1.1", null), ("1.1.1", 5)).Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await medicos[0].Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new { valores = new object?[] { null } }).Rechaza(HttpStatusCode.BadRequest, "indicador");
        await medicos[0].Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new { }).Rechaza(HttpStatusCode.BadRequest, "valores");
        Assert.Equal(1, (await MiEntrega(medicos[0])).Valores.Single(v => v.Codigo == "1.1.1").Cantidad);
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
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa);
        var id = (await MiEntrega(medicos[0])).Id;

        var conCero = await (await Guardar(medicos[0], id, ("1.1.1", 0), ("1.1.2", 3))).Leer<EntregaDetalle>();
        Assert.Equal((0, null), (conCero.Valores.Single(v => v.Codigo == "1.1.1").Cantidad, conCero.Valores.Single(v => v.Codigo == "1.1.3").Cantidad));
        Assert.Equal((2, 71), (conCero.Llenos, conCero.Total));

        var borrado = await (await Guardar(medicos[0], id, ("1.1.2", null))).Leer<EntregaDetalle>();
        Assert.Null(borrado.Valores.Single(v => v.Codigo == "1.1.2").Cantidad);
        Assert.Equal(1, (await MiEntrega(medicos[0])).Llenos);
    }

    [Fact]
    public async Task Sin_actividad_pone_cero_solo_en_lo_vacio_de_la_seccion()
    {
        var (empresa, medicos) = await Preparar();
        await AbrirPara(empresa);
        var id = (await MiEntrega(medicos[0])).Id;
        await Guardar(medicos[0], id, ("5.4", 7));

        var seccion = await (await SinActividad(medicos[0], id, 5)).Leer<EntregaDetalle>();
        Assert.Equal(10, seccion.Llenos);
        Assert.Equal((7, 0), (seccion.Valores.Single(v => v.Codigo == "5.4").Cantidad, seccion.Valores.Single(v => v.Codigo == "5.10").Cantidad));
        await SinActividad(medicos[0], id, 99).Rechaza(HttpStatusCode.BadRequest, "sección");

        Assert.Equal(71, (await (await SinActividad(medicos[0], id)).Leer<EntregaDetalle>()).Llenos);
    }

    [Fact]
    public async Task Los_indicadores_que_piden_detalle_no_se_envian_sin_el()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = await AbrirPara(empresa);
        var (ana, id) = (medicos[0], (await MiEntrega(medicos[0])).Id);
        Task<HttpResponseMessage> Poner(string codigo, int? cantidad, string? detalle) =>
            ana.Cliente.PutAsJsonAsync($"/api/entregas/{id}/valores", new ValoresDatos([new ValorNuevo(codigo, cantidad, detalle)]));

        await SinActividad(ana, id);
        await Guardar(ana, id, ("5.10", 2));
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "5.10");
        await Poner("1.1.1", 1, "algo").Rechaza(HttpStatusCode.BadRequest, "1.1.1");
        await Poner("5.10", null, "algo").Rechaza(HttpStatusCode.BadRequest, "cantidad");
        await Poner("5.10", 2, new string('x', 501)).Rechaza(HttpStatusCode.BadRequest, "500");

        await (await Poner("5.10", 2, " Manejo defensivo ")).Leer<EntregaDetalle>();
        await (await Enviar(ana, id)).Leer<EntregaDetalle>();
        Assert.Equal("Manejo defensivo", (await Ver(reporte.Id)).Indicadores.Single(i => i.Codigo == "5.10").Partes.Single().Detalle);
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
        static long? Anterior(EntregaDetalle entrega, string codigo) => entrega.Valores.Single(v => v.Codigo == codigo).MesAnterior;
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
        await _supervisor.GetAsync($"/api/entregas/{ajena}").Rechaza(HttpStatusCode.NotFound);
    }

    // --- Enviar

    [Fact]
    public async Task No_se_envia_con_vacios_y_enviada_ya_no_se_toca()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = await AbrirPara(empresa);
        var (ana, id) = (medicos[0], (await MiEntrega(medicos[0])).Id);

        await SinActividad(ana, id);
        await Guardar(ana, id, ("1.1.1", null), ("10.8", null));
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "Faltan 2 indicadores: 1.1.1, 10.8");
        await Guardar(ana, id, ("1.1.1", 0), ("10.8", 0));
        var enviada = await (await Enviar(ana, id)).Leer<EntregaDetalle>();

        Assert.Equal(EstadoEntrega.Enviada, enviada.Estado);
        await Guardar(ana, id, ("1.1.1", 5)).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        await SinActividad(ana, id).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        var despues = await Ver(reporte.Id);
        Assert.Equal(EstadoReporte.EnRevision, despues.Estado);
        Assert.NotNull(despues.Entregas.Single().EnviadaEl);
    }

    [Fact]
    public async Task Lo_que_no_cuadra_se_envia_solo_con_una_explicacion_que_ve_el_supervisor()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = await AbrirPara(empresa);
        var (ana, id) = (medicos[0], (await MiEntrega(medicos[0])).Id);
        await SinActividad(ana, id);

        var conAviso = await (await Guardar(ana, id, ("1.3.2", 3))).Leer<EntregaDetalle>();
        Assert.Equal("A1", conAviso.Avisos.Single().Regla);
        await Enviar(ana, id).Rechaza(HttpStatusCode.BadRequest, "A1");
        await Enviar(ana, id, ("A1", " ")).Rechaza(HttpStatusCode.BadRequest, "A1");
        await Enviar(ana, id, ("A1", "Se citó a cesados de octubre"), ("A7", "No viene al caso")).ContinueWith(r => r.Result.Leer<EntregaDetalle>()).Unwrap();

        var aviso = (await Ver(reporte.Id)).Avisos.Single();
        Assert.Equal("A1", aviso.Regla);
        Assert.Equal(("Persona de prueba", "Se citó a cesados de octubre"), aviso.Explicaciones.Select(e => (e.Medico, e.Texto)).Single());
        Assert.Equal("Se citó a cesados de octubre", (await MiEntrega(ana)).Avisos.Single().Explicacion);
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

    // --- Revisar y cerrar

    [Fact]
    public async Task Dos_medicos_envian_se_devuelve_una_se_corrige_y_se_cierra()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        await Entregar(medicos[0], null, ("1.1.1", 10));
        await Cerrar(reporte).Rechaza(HttpStatusCode.BadRequest, "1 entrega");
        var deLuis = await Entregar(medicos[1], null, ("1.1.1", 15));
        Assert.Equal(EstadoReporte.EnRevision, (await Ver(reporte)).Estado);

        await Devolver(reporte, deLuis.Id, " ").Rechaza(HttpStatusCode.BadRequest, "motivo");
        var devuelto = await (await Devolver(reporte, deLuis.Id, "Revisa los aptos")).Leer<ReporteDetalle>();
        Assert.Equal(EstadoReporte.Abierto, devuelto.Estado);
        var paraCorregir = await MiEntrega(medicos[1]);
        Assert.Equal((EstadoEntrega.Devuelta, "Revisa los aptos"), (paraCorregir.Estado, paraCorregir.Observacion));
        await Cerrar(reporte).Rechaza(HttpStatusCode.BadRequest, "1 entrega");

        await Guardar(medicos[1], deLuis.Id, ("1.1.1", 12));
        Assert.Null((await (await Enviar(medicos[1], deLuis.Id)).Leer<EntregaDetalle>()).Observacion);
        var cerrado = await (await Cerrar(reporte)).Leer<ReporteDetalle>();

        Assert.Equal((EstadoReporte.Cerrado, 22L), (cerrado.Estado, cerrado.Indicadores.Single(i => i.Codigo == "1.1.1").Total));
        Assert.Equal("Persona de prueba", cerrado.CerradoPor);
        Assert.NotNull(cerrado.CerradoEl);
        Assert.Equal(22, cerrado.Calculados[0].Valor);
    }

    [Fact]
    public async Task Un_reporte_cerrado_no_cambia_hasta_reabrirlo()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        var deAna = await Entregar(medicos[0], null, ("1.1.1", 10));
        var deLuis = await Entregar(medicos[1]);
        await (await Cerrar(reporte)).Leer<ReporteDetalle>();
        await Contratar(empresa, Inicio);
        await Abrir();

        await Guardar(medicos[0], deAna.Id, ("1.1.1", 99)).Rechaza(HttpStatusCode.BadRequest, "ya fue enviada");
        await Devolver(reporte, deAna.Id, "x").Rechaza(HttpStatusCode.BadRequest, "cerrado");
        await Retirar(reporte, deLuis.Id, "x").Rechaza(HttpStatusCode.BadRequest, "cerrado");
        await CambiarTitular(reporte, medicos[1].Id, "x").Rechaza(HttpStatusCode.BadRequest, "cerrado");
        await Cerrar(reporte).Rechaza(HttpStatusCode.BadRequest, "cerrado");
        await Reabrir(reporte, "").Rechaza(HttpStatusCode.BadRequest, "motivo");
        var igual = await Ver(reporte);
        Assert.Equal((EstadoReporte.Cerrado, 2, 10L), (igual.Estado, igual.Entregas.Count, igual.Indicadores.Single(i => i.Codigo == "1.1.1").Total));

        var reabierto = await (await Reabrir(reporte, "Faltaba un caso")).Leer<ReporteDetalle>();
        Assert.Equal((EstadoReporte.EnRevision, null, null), (reabierto.Estado, reabierto.CerradoPor, reabierto.CerradoEl));
        await Reabrir(reporte, "otra vez").Rechaza(HttpStatusCode.BadRequest, "no está cerrado");
    }

    [Fact]
    public async Task El_historial_dice_quien_cuando_por_que_y_que_cambio()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = (await AbrirPara(empresa)).Id;
        var entrega = await Entregar(medicos[0], null, ("1.1.1", 10));
        await Cerrar(reporte);
        await Reabrir(reporte, "Faltaban dos aptos");
        await Devolver(reporte, entrega.Id, "Corrige los aptos");
        await Guardar(medicos[0], entrega.Id, ("1.1.1", 12), ("1.1.2", 0));
        await Guardar(medicos[0], entrega.Id, ("1.1.3", null));
        await Guardar(medicos[0], entrega.Id, ("1.1.3", 0));
        await Enviar(medicos[0], entrega.Id);
        await Cerrar(reporte);

        var historial = await (await _supervisor.GetAsync($"/api/reportes/{reporte}/historial")).Leer<List<MovimientoDto>>();

        Assert.Equal(
            [
                (Accion.Abierto, null, null, null, null), (Accion.Enviada, null, null, null, null), (Accion.Cerrado, null, null, null, null),
                (Accion.Reabierto, null, null, null, "Faltaban dos aptos"), (Accion.Devuelta, null, null, null, "Corrige los aptos"),
                (Accion.ValorCambiado, "1.1.1", "10", "12", null), (Accion.ValorCambiado, "1.1.3", "0", null, null), (Accion.ValorCambiado, "1.1.3", null, "0", null),
                (Accion.Enviada, null, null, null, null), (Accion.Cerrado, null, null, null, null)
            ],
            historial.Select(m => (m.Accion, m.Codigo, m.Antes, m.Despues, m.Motivo)));
        Assert.All(historial, m => Assert.Equal("Persona de prueba", m.Quien));
        Assert.All(historial, m => Assert.InRange(m.Cuando, DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow));
        Assert.All(historial.Where(m => m.Accion is Accion.Enviada or Accion.Devuelta or Accion.ValorCambiado), m => Assert.Equal("Persona de prueba", m.Medico));
    }

    [Fact]
    public async Task Un_medico_ausente_se_retira_y_se_puede_volver_a_incluir()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        await Entregar(medicos[0], null, ("1.1.1", 10));
        var deLuis = await MiEntrega(medicos[1]);
        await Guardar(medicos[1], deLuis.Id, ("1.1.1", 3));

        await Retirar(reporte, deLuis.Id, null).Rechaza(HttpStatusCode.BadRequest, "motivo");
        var sinLuis = await (await Retirar(reporte, deLuis.Id, "De vacaciones")).Leer<ReporteDetalle>();

        Assert.Equal((EstadoReporte.EnRevision, 10L), (sinLuis.Estado, sinLuis.Indicadores.Single(i => i.Codigo == "1.1.1").Total));
        Assert.Equal(EstadoEntrega.Retirada, (await AbrirPara(empresa)).Entregas.Single(e => e.Id == deLuis.Id).Estado);
        await medicos[1].Cliente.GetAsync($"/api/entregas/{deLuis.Id}").Rechaza(HttpStatusCode.NotFound);
        Assert.Empty(await (await medicos[1].Cliente.GetAsync($"/api/entregas?mes={Pasado}")).Leer<List<EntregaResumen>>());
        await Retirar(reporte, deLuis.Id, "otra vez").Rechaza(HttpStatusCode.BadRequest, "ya está retirada");

        var conLuis = await (await Devolver(reporte, deLuis.Id, "Ya volvió")).Leer<ReporteDetalle>();
        Assert.Equal((EstadoReporte.Abierto, 13L), (conLuis.Estado, conLuis.Indicadores.Single(i => i.Codigo == "1.1.1").Total));
    }

    [Fact]
    public async Task Al_cambiar_de_titular_los_datos_de_la_empresa_pasan_al_nuevo()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        var (ana, luis) = (medicos[0], medicos[1]);
        var deAna = await Entregar(ana, null, ("0.2", 200), ("1.1.1", 10));
        await Entregar(luis, null, ("1.1.1", 15));

        await Retirar(reporte, deAna.Id, "Renunció").Rechaza(HttpStatusCode.BadRequest, "titular");
        await CambiarTitular(reporte, ana.Id, "x").Rechaza(HttpStatusCode.BadRequest, "ya es");
        await CambiarTitular(reporte, 999999, "x").Rechaza(HttpStatusCode.BadRequest, "entrega activa");
        await CambiarTitular(reporte, luis.Id, "").Rechaza(HttpStatusCode.BadRequest, "motivo");
        var cambiado = await (await CambiarTitular(reporte, luis.Id, "Ana renunció")).Leer<ReporteDetalle>();

        Assert.Equal(luis.Id, cambiado.Entregas.Single(e => e.EsTitular).Medico.Id);
        Assert.Equal((200L, 25L), (Total(cambiado, "0.2"), Total(cambiado, "1.1.1")));
        var deLuis = await MiEntrega(luis);
        Assert.Equal((EstadoEntrega.Devuelta, 71, 71), (deLuis.Estado, deLuis.Llenos, deLuis.Total));
        Assert.Contains("titular", deLuis.Observacion);
        Assert.Equal((EstadoEntrega.Enviada, 41), ((await MiEntrega(ana)).Estado, (await MiEntrega(ana)).Total));

        await (await Enviar(luis, deLuis.Id)).Leer<EntregaDetalle>();
        var sinAna = await (await Retirar(reporte, deAna.Id, "Renunció")).Leer<ReporteDetalle>();
        Assert.Equal((EstadoReporte.EnRevision, 200L, 15L), (sinAna.Estado, Total(sinAna, "0.2"), Total(sinAna, "1.1.1")));
        await CambiarTitular(reporte, ana.Id, "x").Rechaza(HttpStatusCode.BadRequest, "entrega activa");
        static long? Total(ReporteDetalle r, string codigo) => r.Indicadores.Single(i => i.Codigo == codigo).Total;
    }

    [Fact]
    public async Task Un_titular_nuevo_que_aun_no_envio_sigue_en_borrador()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;

        await (await CambiarTitular(reporte, medicos[1].Id, "Cambio")).Leer<ReporteDetalle>();

        Assert.Equal(EstadoEntrega.Borrador, (await MiEntrega(medicos[1])).Estado);
    }

    [Fact]
    public async Task Solo_se_devuelve_lo_enviado_o_retirado()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = (await AbrirPara(empresa)).Id;
        var id = (await MiEntrega(medicos[0])).Id;

        await Devolver(reporte, id, "x").Rechaza(HttpStatusCode.BadRequest, "todavía no");
        await Devolver(reporte, 999999, "x").Rechaza(HttpStatusCode.NotFound);
        await Retirar(reporte, 999999, "x").Rechaza(HttpStatusCode.NotFound);
        await Cerrar(999999).Rechaza(HttpStatusCode.NotFound);
        await _supervisor.GetAsync("/api/reportes/999999/historial").Rechaza(HttpStatusCode.NotFound);
    }

    // --- Permisos

    [Fact]
    public async Task Cada_rol_hace_solo_lo_suyo()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = (await AbrirPara(empresa)).Id;
        var ajeno = (await api.Entrar(Rol.Medico)).Cliente;
        var entrega = (await MiEntrega(medicos[0])).Id;

        foreach (var cliente in new[] { medicos[0].Cliente, _admin })
        {
            await cliente.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos(Pasado.ToString())).Rechaza(HttpStatusCode.Forbidden);
            await cliente.PostAsync($"/api/reportes/{reporte}/cerrar", null).Rechaza(HttpStatusCode.Forbidden);
            await cliente.PostAsJsonAsync($"/api/reportes/{reporte}/reabrir", new MotivoDatos("x")).Rechaza(HttpStatusCode.Forbidden);
            await cliente.PostAsJsonAsync($"/api/reportes/{reporte}/entregas/{entrega}/devolver", new MotivoDatos("x")).Rechaza(HttpStatusCode.Forbidden);
            await cliente.PostAsJsonAsync($"/api/reportes/{reporte}/entregas/{entrega}/retirar", new MotivoDatos("x")).Rechaza(HttpStatusCode.Forbidden);
            await cliente.PutAsJsonAsync($"/api/reportes/{reporte}/titular", new TitularDatos(1, "x")).Rechaza(HttpStatusCode.Forbidden);
        }

        await medicos[0].Cliente.GetAsync("/api/reportes").Rechaza(HttpStatusCode.Forbidden);
        await medicos[0].Cliente.GetAsync($"/api/reportes/{reporte}/historial").Rechaza(HttpStatusCode.Forbidden);
        Assert.Equal(HttpStatusCode.OK, (await _admin.GetAsync("/api/reportes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await medicos[0].Cliente.GetAsync($"/api/reportes/{reporte}")).StatusCode);
        await ajeno.GetAsync($"/api/reportes/{reporte}").Rechaza(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Un_medico_que_dejo_la_empresa_sigue_viendo_el_reporte_que_lleno()
    {
        var (empresa, _) = await Preparar();
        var salio = await Contratar(empresa, Inicio, Pasado.Ultimo);
        var reporte = (await AbrirPara(empresa)).Id;
        var entrega = (await MiEntrega(salio)).Id;

        Assert.Equal(HttpStatusCode.OK, (await salio.Cliente.GetAsync($"/api/reportes/{reporte}")).StatusCode);
        await (await Retirar(reporte, entrega, "Ya no trabaja aquí")).Leer<ReporteDetalle>();
        await salio.Cliente.GetAsync($"/api/reportes/{reporte}").Rechaza(HttpStatusCode.NotFound);
    }

    // --- A la vez

    [Fact]
    public async Task No_se_cierra_un_reporte_mientras_otro_devuelve_una_entrega()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = (await AbrirPara(empresa)).Id;
        await Entregar(medicos[0]);
        var autor = new Autor(medicos[0].Id, DateTimeOffset.UtcNow);

        await api.ConBase(async una => await api.ConBase(async otra =>
        {
            var (a, b) = (await Cargar(una), await Cargar(otra));
            a.Devolver(a.Entregas.Single(), "x", autor);
            b.Cerrar(autor);

            await una.SaveChangesAsync();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => otra.SaveChangesAsync());
        }));

        Task<Reporte> Cargar(DbContext db) => db.Set<Reporte>().Include(r => r.Entregas).SingleAsync(r => r.Id == reporte);
    }

    [Fact]
    public async Task No_se_guarda_un_valor_mientras_se_envia_en_otra_ventana()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = (await AbrirPara(empresa)).Id;
        var id = (await MiEntrega(medicos[0])).Id;
        await (await SinActividad(medicos[0], id)).Leer<EntregaDetalle>();
        var autor = new Autor(medicos[0].Id, DateTimeOffset.UtcNow);

        await api.ConBase(async una => await api.ConBase(async otra =>
        {
            var catalogo = await una.CargarCatalogoAsync(default);
            var (a, b) = (await Cargar(una), await Cargar(otra));
            a.Enviar(a.Entregas.Single(), new Dictionary<string, string?>(), catalogo, null, autor);
            b.Guardar(b.Entregas.Single(), [new ValorNuevo("1.1.1", 9, null)], catalogo, autor);

            await una.SaveChangesAsync();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => otra.SaveChangesAsync());
        }));

        Task<Reporte> Cargar(DbContext db) => db.Set<Reporte>().Include(r => r.Entregas).ThenInclude(e => e.Valores).SingleAsync(r => r.Id == reporte);
    }
}

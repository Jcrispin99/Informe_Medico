using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Comun;
using InfMen.Api.Empresas;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace InfMen.Pruebas;

public sealed class AbrirMesPruebas(ApiDePrueba api) : CicloDelMes(api)
{
    [Fact]
    public async Task Abrir_crea_un_reporte_por_empresa_con_una_entrega_por_medico()
    {
        var (empresa, medicos) = await Preparar(3);

        var reporte = await AbrirPara(empresa);

        Assert.Equal(EstadoReporte.Abierto, reporte.Estado);
        Assert.Equal(medicos.Select(m => m.Id), reporte.Entregas.Select(e => e.Medico.Id));
        Assert.Equal((medicos[0].Id, 71), reporte.Entregas.Where(e => e.EsTitular).Select(e => (e.Medico.Id, e.Total)).Single());
        Assert.Equal([41, 41], reporte.Entregas.Where(e => !e.EsTitular).Select(e => e.Total));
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
    public async Task Un_medico_asignado_sin_fechas_recibe_su_entrega_de_cualquier_mes()
    {
        var (empresa, _) = await Preparar();
        var sinFechas = await Contratar(empresa, null);

        foreach (var mes in new[] { Mes.De(Inicio), Pasado })
            Assert.Contains((await AbrirPara(empresa, mes)).Entregas, e => e.Medico.Id == sinFechas.Id);
    }

    [Fact]
    public async Task Las_empresas_sin_orden_o_sin_abrir_se_muestran_con_el_motivo()
    {
        var sinOrden = (await (await Admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), "Sin orden"))).Leer<EmpresaDetalle>()).Id;
        var inactiva = (await (await Admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), "Inactiva"))).Leer<EmpresaDetalle>());
        await Admin.PutAsJsonAsync($"/api/empresas/{inactiva.Id}", new EmpresaDatos(inactiva.Ruc, "Inactiva", Activa: false));
        var tablero = await Abrir();
        var (sinAbrir, _) = await Preparar();

        var faltaOrden = tablero.SinReporte.Single(e => e.Id == sinOrden);
        Assert.False(faltaOrden.TieneOrden);
        Assert.Contains("orden de servicio", faltaOrden.Motivo);
        Assert.DoesNotContain(tablero.SinReporte, e => e.Id == inactiva.Id);
        tablero = await (await Supervisor.GetAsync("/api/reportes")).Leer<Tablero>();
        Assert.Equal((Pasado.ToString(), Pasado.Limite), (tablero.Mes, tablero.Limite));
        var faltaAbrir = tablero.SinReporte.Single(e => e.Id == sinAbrir);
        Assert.True(faltaAbrir.TieneOrden);
        Assert.Contains("abrir", faltaAbrir.Motivo);
        Assert.DoesNotContain(tablero.Reportes, r => r.Empresa.Id == sinAbrir);
    }

    [Fact]
    public async Task No_se_abre_un_mes_futuro_pero_si_el_actual()
    {
        var actual = Mes.De(Hoy);
        var siguiente = Mes.De(actual.Ultimo.AddDays(1));

        await Supervisor.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos(siguiente.ToString())).Rechaza(HttpStatusCode.BadRequest, "todavía no empieza");
        await Supervisor.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos("noviembre")).Rechaza(HttpStatusCode.BadRequest, "2026-11");
        Assert.Equal(actual.ToString(), (await Abrir(actual)).Mes);
    }

    [Fact]
    public async Task Un_medico_desactivado_no_recibe_entrega_salvo_que_sea_el_titular()
    {
        var (empresa, medicos) = await Preparar(2);
        var ids = medicos.Select(m => m.Id).ToArray();
        await Api.ConBase(db => db.Usuarios.Where(u => ids.Contains(u.Id)).ExecuteUpdateAsync(c => c.SetProperty(u => u.Activo, false)));

        Assert.Equal(medicos[0].Id, (await AbrirPara(empresa)).Entregas.Single().Medico.Id);
    }

    [Fact]
    public async Task El_reporte_conserva_su_orden_y_su_titular_aunque_la_empresa_cambie()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = await AbrirPara(empresa);
        var orden = (await (await Admin.GetAsync($"/api/empresas/{empresa}")).Leer<EmpresaDetalle>()).Ordenes.Single().Id;

        await (await Admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{orden}", new OrdenDatos("OS-NUEVA", Inicio, null, medicos[1].Id))).Leer<EmpresaDetalle>();
        await Abrir();

        var despues = await Ver(reporte.Id);
        Assert.Equal("OS-1", despues.OrdenNumero);
        Assert.Equal(medicos[0].Id, despues.Entregas.Single(e => e.EsTitular).Medico.Id);
    }

    [Fact]
    public async Task El_sistema_abre_solo_el_mes_que_termino_y_el_actual()
    {
        var (empresa, medicos) = await Preparar();

        await AbrirSolo();

        foreach (var mes in new[] { Pasado, Mes.De(Hoy) })
        {
            var reporte = (await VerTablero(mes)).Reportes.Single(r => r.Empresa.Id == empresa);
            Assert.Equal((Accion.Abierto, "Sistema", null), (await Historial(reporte.Id)).Select(m => (m.Accion, m.Quien, m.Medico)).Single());
            Assert.Equal(mes.Limite, (await MiEntrega(medicos[0], mes)).Limite);
        }
    }

    [Fact]
    public async Task Si_la_orden_se_carga_tarde_el_sistema_abre_el_mes_en_su_siguiente_revision()
    {
        var actual = Mes.De(Hoy);
        var empresa = (await (await Admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), "Sin orden aún"))).Leer<EmpresaDetalle>()).Id;
        var medico = await Contratar(empresa, null);
        await AbrirSolo();
        Assert.False((await VerTablero(actual)).SinReporte.Single(e => e.Id == empresa).TieneOrden);

        await (await Admin.PostAsJsonAsync($"/api/empresas/{empresa}/ordenes", new OrdenDatos("OS-1", actual.Primero, null, medico.Id))).Leer<EmpresaDetalle>();
        await AbrirSolo();

        Assert.Equal(medico.Id, (await VerTablero(actual)).Reportes.Single(r => r.Empresa.Id == empresa).Entregas.Single().Medico.Id);
        Assert.False((await VerTablero(Pasado)).SinReporte.Single(e => e.Id == empresa).TieneOrden);
    }

    private async Task AbrirSolo()
    {
        using var automatica = new AperturaAutomatica(
            Api.Services.GetRequiredService<IServiceScopeFactory>(), Api.Services.GetRequiredService<Calendario>(), NullLogger<AperturaAutomatica>.Instance);
        await automatica.AbrirMesesAsync(default);
    }

    private async Task<Tablero> VerTablero(Mes mes) => await (await Supervisor.GetAsync($"/api/reportes?mes={mes}")).Leer<Tablero>();

    [Fact]
    public async Task Un_mes_se_puede_abrir_desde_su_primer_dia_en_Peru()
    {
        var (empresa, _) = await Preparar();
        Task AbrirMarzo(string ahora) => Api.ConBase(db => db.AbrirAsync(Mes.Crear("2026-03"), null, new Calendario(new RelojFijo(DateTimeOffset.Parse(ahora))), default));

        await Assert.ThrowsAsync<ReglaIncumplidaException>(() => AbrirMarzo("2026-03-01T04:59:59Z"));
        await AbrirMarzo("2026-03-01T05:00:00Z");

        Assert.Contains((await (await Supervisor.GetAsync("/api/reportes?mes=2026-03")).Leer<Tablero>()).Reportes, r => r.Empresa.Id == empresa);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }

    [Fact]
    public async Task Si_cambio_la_orden_a_mitad_de_mes_vale_la_ultima()
    {
        var (empresa, medicos) = await Preparar(2);
        var orden = (await (await Admin.GetAsync($"/api/empresas/{empresa}")).Leer<EmpresaDetalle>()).Ordenes.Single().Id;
        var cambio = Pasado.Primero.AddDays(10);
        await (await Admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{orden}", new OrdenDatos("OS-1", Inicio, cambio.AddDays(-1), medicos[0].Id))).Leer<EmpresaDetalle>();
        await (await Admin.PostAsJsonAsync($"/api/empresas/{empresa}/ordenes", new OrdenDatos("OS-2", cambio, null, medicos[1].Id))).Leer<EmpresaDetalle>();

        var reporte = await Ver((await AbrirPara(empresa)).Id);

        Assert.Equal(("OS-2", medicos[1].Id), (reporte.OrdenNumero, reporte.Entregas.Single(e => e.EsTitular).Medico.Id));
        Assert.Equal("OS-1", (await Ver((await AbrirPara(empresa, Pasado.Anterior)).Id)).OrdenNumero);
    }

    [Fact]
    public async Task El_tablero_va_por_orden_alfabetico_y_cada_empresa_sale_una_vez()
    {
        var conReporte = new[] { (await Preparar(nombre: "Zeta")).Empresa, (await Preparar(nombre: "Alfa")).Empresa };
        var sinOrden = new List<int>();
        foreach (var nombre in new[] { "Zinc", "Acero" })
            sinOrden.Add((await (await Admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), nombre))).Leer<EmpresaDetalle>()).Id);

        var tablero = await Abrir();

        Assert.Equal(["Alfa", "Zeta"], tablero.Reportes.Where(r => conReporte.Contains(r.Empresa.Id)).Select(r => r.Empresa.RazonSocial));
        Assert.Equal(["Acero", "Zinc"], tablero.SinReporte.Where(e => sinOrden.Contains(e.Id)).Select(e => e.RazonSocial));
        Assert.Empty(tablero.SinReporte.Select(e => e.Id).Intersect(tablero.Reportes.Select(r => r.Empresa.Id)));
    }

    [Fact]
    public async Task Si_otro_abre_el_mes_a_la_vez_se_agrega_solo_lo_que_falta()
    {
        var (empresa, _) = await Preparar();
        var calendario = Api.Services.GetRequiredService<Calendario>();
        var guardados = 0;

        await Api.ConBase(una => Api.ConBase(async otra =>
        {
            una.SavingChanges += (_, _) =>
            {
                if (guardados++ == 0) otra.AbrirAsync(Pasado, null, calendario, default).GetAwaiter().GetResult();
            };
            await una.AbrirAsync(Pasado, null, calendario, default);
        }));

        Assert.Equal(2, guardados);
        Assert.Single((await AbrirPara(empresa)).Entregas);
    }

    [Fact]
    public async Task Si_abrir_el_mes_falla_siempre_se_rinde_y_lo_dice()
    {
        var intentos = 0;

        await Api.ConBase(async db =>
        {
            db.SavingChanges += (_, _) => { intentos++; throw new DbUpdateException(); };
            await Assert.ThrowsAsync<DbUpdateException>(() => db.AbrirAsync(Pasado, null, Api.Services.GetRequiredService<Calendario>(), default));
        });

        Assert.Equal(3, intentos);
    }

    [Fact]
    public async Task Un_error_al_abrir_solo_queda_en_el_registro_y_no_detiene_al_sistema()
    {
        var registro = new RegistroDePrueba();
        using var automatica = new AperturaAutomatica(new SinBase(), new Calendario(TimeProvider.System), registro);

        await automatica.StartAsync(default);

        Assert.Equal("sin base", (await registro.PrimerError.Task.WaitAsync(TimeSpan.FromSeconds(10))).Message);
        Assert.False(automatica.ExecuteTask!.IsCompleted);
        await automatica.StopAsync(default);
    }

    private sealed class SinBase : IServiceScopeFactory
    {
        public IServiceScope CreateScope() => throw new InvalidOperationException("sin base");
    }

    private sealed class RegistroDePrueba : ILogger<AperturaAutomatica>
    {
        public TaskCompletionSource<Exception> PrimerError { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error) PrimerError.TrySetResult(exception!);
        }
    }
}

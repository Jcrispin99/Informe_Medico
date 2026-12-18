using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Reportes;
using InfMen.Dominio.Reportes;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Pruebas;

public sealed class RevisarPruebas(ApiDePrueba api) : CicloDelMes(api)
{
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

        var historial = await (await Supervisor.GetAsync($"/api/reportes/{reporte}/historial")).Leer<List<MovimientoDto>>();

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
        await Supervisor.GetAsync("/api/reportes/999999/historial").Rechaza(HttpStatusCode.NotFound);
    }

    // --- Permisos

    [Fact]
    public async Task Cada_rol_hace_solo_lo_suyo()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = (await AbrirPara(empresa)).Id;
        var ajeno = (await Api.Entrar(Rol.Medico)).Cliente;
        var entrega = (await MiEntrega(medicos[0])).Id;

        foreach (var cliente in new[] { medicos[0].Cliente, Admin })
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
        Assert.Equal(HttpStatusCode.OK, (await Admin.GetAsync("/api/reportes")).StatusCode);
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

        await Api.ConBase(async una => await Api.ConBase(async otra =>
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

        await Api.ConBase(async una => await Api.ConBase(async otra =>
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

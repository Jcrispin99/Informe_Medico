using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using InfMen.Api.Comun;
using InfMen.Api.Empresas;
using InfMen.Api.Usuarios;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Pruebas;

public sealed class EmpresasPruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>, IAsyncLifetime
{
    private static readonly DateOnly Hoy = new Calendario(TimeProvider.System).Hoy;
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 4, 5, 6];
    private HttpClient _admin = null!;

    public async Task InitializeAsync() => _admin = await api.ClienteDe(ApiDePrueba.Admin.Correo);
    public Task DisposeAsync() => Task.CompletedTask;

    private static EmpresaDatos Datos(string? ruc = null) => new(
        ruc ?? RucPruebas.Nuevo(), "Minera Ejemplo S.A.C.", "Ejemplo", "Av. Uno 123", "Contacto@Ejemplo.test", "01 555 0000", "Rosa Díaz");

    private async Task<EmpresaDetalle> Crear() => await (await _admin.PostAsJsonAsync("/api/empresas", Datos())).Leer<EmpresaDetalle>();

    private Task<HttpResponseMessage> Asignar(int empresa, int medico, DateOnly? desde, DateOnly? hasta = null, params int[] ordenes) =>
        _admin.PostAsJsonAsync($"/api/empresas/{empresa}/medicos", new AsignacionDatos(medico, desde, hasta, ordenes));

    private Task<HttpResponseMessage> Ordenar(int empresa, string numero, int? titular, DateOnly? desde, DateOnly? hasta = null) =>
        _admin.PostAsJsonAsync($"/api/empresas/{empresa}/ordenes", new OrdenDatos(numero, desde, hasta, titular));

    private static DateOnly Dia(int mes, int dia) => new(2026, mes, dia);

    private async Task<(EmpresaDetalle Empresa, int Titular)> CrearConTitular()
    {
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var empresa = await Crear();
        return (await (await Asignar(empresa.Id, medico, Dia(1, 1))).Leer<EmpresaDetalle>(), medico);
    }

    // --- Datos de la empresa

    [Fact]
    public async Task Se_crea_y_se_vuelve_a_leer_igual()
    {
        var datos = Datos();
        var respuesta = await _admin.PostAsJsonAsync("/api/empresas", datos);
        var creada = await respuesta.Leer<EmpresaDetalle>();

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var leida = await (await _admin.GetAsync(respuesta.Headers.Location)).Leer<EmpresaDetalle>();
        Assert.Equivalent(creada, leida, strict: true);
        Assert.Equal(
            (datos.Ruc, datos.RazonSocial, datos.NombreComercial, datos.Direccion, "contacto@ejemplo.test", datos.Telefono, datos.Contacto, true, false),
            (leida.Ruc, leida.RazonSocial, leida.NombreComercial, leida.Direccion, leida.Correo, leida.Telefono, leida.Contacto, leida.Activa, leida.TieneLogo));
    }

    [Fact]
    public async Task Solo_el_ruc_y_la_razon_social_son_obligatorios()
    {
        var creada = await (await _admin.PostAsJsonAsync("/api/empresas", new { ruc = RucPruebas.Nuevo(), razonSocial = " Mínima ", telefono = "  " })).Leer<EmpresaDetalle>();
        Assert.Equal(("Mínima", null, null), (creada.RazonSocial, creada.Telefono, creada.Correo));

        await _admin.PostAsJsonAsync("/api/empresas", new { ruc = RucPruebas.Nuevo() }).Rechaza(HttpStatusCode.BadRequest, "razón social");
        await _admin.PostAsJsonAsync("/api/empresas", new { razonSocial = "Sin RUC" }).Rechaza(HttpStatusCode.BadRequest, "RUC");
        await _admin.PostAsJsonAsync("/api/empresas", Datos() with { Correo = "no es correo" }).Rechaza(HttpStatusCode.BadRequest, "correo");
    }

    [Fact]
    public async Task Un_texto_demasiado_largo_se_rechaza_diciendo_cual()
    {
        static string De(int largo) => new('x', largo);
        async Task Falla(EmpresaDatos datos, string mensaje) =>
            await _admin.PostAsJsonAsync("/api/empresas", datos).Rechaza(HttpStatusCode.BadRequest, mensaje);

        await Falla(Datos() with { RazonSocial = De(201) }, "la razón social admite hasta 200");
        await Falla(Datos() with { NombreComercial = De(201) }, "el nombre comercial admite hasta 200");
        await Falla(Datos() with { Direccion = De(301) }, "la dirección admite hasta 300");
        await Falla(Datos() with { Telefono = De(51) }, "el teléfono admite hasta 50");
        await Falla(Datos() with { Contacto = De(201) }, "el contacto admite hasta 200");
        await (await _admin.PostAsJsonAsync("/api/empresas", Datos() with { RazonSocial = De(200) })).Leer<EmpresaDetalle>();
    }

    [Fact]
    public async Task No_se_repite_el_ruc()
    {
        var (una, otra) = (await Crear(), await Crear());

        await _admin.PostAsJsonAsync("/api/empresas", Datos(una.Ruc)).Rechaza(HttpStatusCode.Conflict, "RUC");
        await _admin.PutAsJsonAsync($"/api/empresas/{otra.Id}", Datos(una.Ruc)).Rechaza(HttpStatusCode.Conflict, "RUC");
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/empresas/{una.Id}", Datos(una.Ruc))).StatusCode);
    }

    [Fact]
    public async Task Se_corrige_y_se_desactiva_sin_borrarla()
    {
        var empresa = await Crear();
        var ruta = $"/api/empresas/{empresa.Id}";

        var corregida = await (await _admin.PutAsJsonAsync(ruta, Datos(empresa.Ruc) with { RazonSocial = "Otro nombre", Activa = false })).Leer<EmpresaDetalle>();
        Assert.Equal(("Otro nombre", false), (corregida.RazonSocial, corregida.Activa));

        var sinDecirActiva = await (await _admin.PutAsJsonAsync(ruta, Datos(empresa.Ruc))).Leer<EmpresaDetalle>();
        Assert.False(sinDecirActiva.Activa);
        Assert.Contains((await (await _admin.GetAsync("/api/empresas")).Leer<List<EmpresaResumen>>()), e => e.Id == empresa.Id && !e.Activa);
    }

    [Fact]
    public async Task Lo_que_no_existe_responde_404()
    {
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var id = (await Crear()).Id;

        await _admin.GetAsync("/api/empresas/999999").Rechaza(HttpStatusCode.NotFound);
        await _admin.PutAsJsonAsync("/api/empresas/999999", Datos()).Rechaza(HttpStatusCode.NotFound);
        await Asignar(999999, medico, Hoy).Rechaza(HttpStatusCode.NotFound);
        await _admin.PutAsJsonAsync($"/api/empresas/{id}/medicos/999999", new AsignacionDatos(medico, Hoy, null)).Rechaza(HttpStatusCode.NotFound);
        await _admin.DeleteAsync($"/api/empresas/{id}/medicos/999999").Rechaza(HttpStatusCode.NotFound);
        await _admin.PutAsJsonAsync($"/api/empresas/{id}/ordenes/999999", new OrdenDatos("X", Hoy, null, medico)).Rechaza(HttpStatusCode.NotFound);
        await _admin.GetAsync($"/api/empresas/{id}/logo").Rechaza(HttpStatusCode.NotFound);
    }

    // --- Quién puede qué

    [Fact]
    public async Task El_supervisor_carga_una_empresa_de_principio_a_fin()
    {
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var (_, supervisor) = await api.Entrar(Rol.Supervisor);
        var empresa = await (await supervisor.PostAsJsonAsync("/api/empresas", Datos())).Leer<EmpresaDetalle>();
        var ruta = $"/api/empresas/{empresa.Id}";

        Assert.Equal(HttpStatusCode.NoContent, (await supervisor.PutAsync($"{ruta}/logo", Archivo(Png))).StatusCode);
        var asignada = await (await supervisor.PostAsJsonAsync($"{ruta}/medicos", new AsignacionDatos(medico, Dia(1, 1), null))).Leer<EmpresaDetalle>();
        var rutaMedico = $"{ruta}/medicos/{Assert.Single(asignada.Medicos).Id}";
        await (await supervisor.PutAsJsonAsync(rutaMedico, new AsignacionDatos(medico, Dia(1, 2), null))).Leer<EmpresaDetalle>();
        var ordenada = await (await supervisor.PostAsJsonAsync($"{ruta}/ordenes", new OrdenDatos("OS-1", Dia(2, 1), null, medico))).Leer<EmpresaDetalle>();
        var rutaOrden = $"{ruta}/ordenes/{Assert.Single(ordenada.Ordenes).Id}";
        await (await supervisor.PutAsJsonAsync(rutaOrden, new OrdenDatos("OS-2", Dia(2, 1), null, medico))).Leer<EmpresaDetalle>();
        var final = await (await supervisor.PutAsJsonAsync(ruta, Datos(empresa.Ruc) with { RazonSocial = "Otro nombre", Activa = false })).Leer<EmpresaDetalle>();

        Assert.Equal(("Otro nombre", false, true), (final.RazonSocial, final.Activa, final.TieneLogo));
        Assert.Equal(Dia(1, 2), Assert.Single(final.Medicos).Desde);
        Assert.Equal("OS-2", Assert.Single(final.Ordenes).Numero);
    }

    [Fact]
    public async Task El_supervisor_quita_una_asignacion_hecha_por_error()
    {
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var (_, supervisor) = await api.Entrar(Rol.Supervisor);
        var empresa = await Crear();
        var asignada = await (await Asignar(empresa.Id, medico, Dia(1, 1))).Leer<EmpresaDetalle>();

        var final = await (await supervisor.DeleteAsync($"/api/empresas/{empresa.Id}/medicos/{asignada.Medicos.Single().Id}")).Leer<EmpresaDetalle>();

        Assert.Empty(final.Medicos);
    }

    [Theory]
    [InlineData(Rol.Supervisor)]
    [InlineData(Rol.Administrador)]
    public async Task Quien_asigna_ve_solo_a_los_medicos_con_acceso_y_sin_su_correo(Rol rol)
    {
        var (id, cliente) = await api.Entrar(rol);
        async Task<int> Medico(string nombre, bool activo)
        {
            var medico = (await api.Entrar(Rol.Medico)).Id;
            await (await _admin.PutAsJsonAsync($"/api/usuarios/{medico}", new UsuarioCambios(nombre, $"{Guid.NewGuid():N}@infmen.test", null, activo))).Leer<UsuarioDetalle>();
            return medico;
        }
        var (zoe, ana, sinAcceso) = (await Medico("Zoe Paz", true), await Medico("Ana Ruiz", true), await Medico("Se Fue", false));

        var respuesta = await cliente.GetAsync("/api/medicos");
        var lista = await respuesta.Leer<List<MedicoDto>>();

        Assert.Equal([new MedicoDto(ana, "Ana Ruiz", true), new MedicoDto(zoe, "Zoe Paz", true)], lista.Where(m => m.Id == ana || m.Id == zoe));
        Assert.DoesNotContain(lista, m => m.Id == sinAcceso || m.Id == id);
        Assert.DoesNotContain("@", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task El_medico_no_cambia_datos_ni_ve_a_los_demas_medicos()
    {
        var (id, cliente) = await api.Entrar(Rol.Medico);
        var ruta = $"/api/empresas/{(await Crear()).Id}";

        await cliente.GetAsync("/api/medicos").Rechaza(HttpStatusCode.Forbidden);
        await cliente.PostAsJsonAsync("/api/empresas", Datos()).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PutAsJsonAsync(ruta, Datos()).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PutAsync($"{ruta}/logo", Archivo(Png)).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PostAsJsonAsync($"{ruta}/medicos", new AsignacionDatos(id, Hoy, null)).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PutAsJsonAsync($"{ruta}/medicos/1", new AsignacionDatos(id, Hoy, null)).Rechaza(HttpStatusCode.Forbidden);
        await cliente.DeleteAsync($"{ruta}/medicos/1").Rechaza(HttpStatusCode.Forbidden);
        await cliente.PostAsJsonAsync($"{ruta}/ordenes", new OrdenDatos("X", Hoy, null, id)).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PutAsJsonAsync($"{ruta}/ordenes/1", new OrdenDatos("X", Hoy, null, id)).Rechaza(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(-5, null, true)]
    [InlineData(0, 0, true)]
    [InlineData(-5, -1, false)]
    [InlineData(1, null, false)]
    [InlineData(null, null, true)]
    [InlineData(null, -1, false)]
    public async Task El_medico_solo_ve_las_empresas_que_tiene_asignadas_hoy(int? desde, int? hasta, bool laVe)
    {
        var (medico, cliente) = await api.Entrar(Rol.Medico);
        var (suya, ajena) = (await Crear(), await Crear());
        await _admin.PutAsync($"/api/empresas/{suya.Id}/logo", Archivo(Png));
        static DateOnly? Dentro(int? dias) => dias is { } d ? Hoy.AddDays(d) : null;
        await (await Asignar(suya.Id, medico, Dentro(desde), Dentro(hasta))).Leer<EmpresaDetalle>();

        var lista = await (await cliente.GetAsync("/api/empresas")).Leer<List<EmpresaResumen>>();
        var esperado = laVe ? HttpStatusCode.OK : HttpStatusCode.NotFound;

        Assert.Equal(laVe ? [suya.Id] : [], lista.Select(e => e.Id));
        Assert.Equal(esperado, (await cliente.GetAsync($"/api/empresas/{suya.Id}")).StatusCode);
        Assert.Equal(esperado, (await cliente.GetAsync($"/api/empresas/{suya.Id}/logo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync($"/api/empresas/{ajena.Id}")).StatusCode);
    }

    [Fact]
    public async Task El_supervisor_ve_todas_en_orden_alfabetico()
    {
        var (_, supervisor) = await api.Entrar(Rol.Supervisor);
        await _admin.PostAsJsonAsync("/api/empresas", Datos() with { RazonSocial = "Zeta" });
        await _admin.PostAsJsonAsync("/api/empresas", Datos() with { RazonSocial = "Alfa" });

        var nombres = (await (await supervisor.GetAsync("/api/empresas")).Leer<List<EmpresaResumen>>()).Select(e => e.RazonSocial).ToList();

        Assert.Contains("Zeta", nombres);
        Assert.Equal(nombres.Order(StringComparer.Ordinal), nombres);
    }

    // --- Médicos asignados

    [Fact]
    public async Task Solo_se_asignan_medicos_activos()
    {
        var empresa = (await Crear()).Id;
        var supervisor = (await api.Entrar(Rol.Supervisor)).Id;
        var inactivo = (await api.Entrar(Rol.Medico)).Id;
        await api.ConBase(db => db.Usuarios.Where(u => u.Id == inactivo).ExecuteUpdateAsync(c => c.SetProperty(u => u.Activo, false)));

        await Asignar(empresa, supervisor, Hoy).Rechaza(HttpStatusCode.BadRequest, "médico activo");
        await Asignar(empresa, inactivo, Hoy).Rechaza(HttpStatusCode.BadRequest, "médico activo");
        await Asignar(empresa, 999999, Hoy).Rechaza(HttpStatusCode.BadRequest, "médico activo");
    }

    [Fact]
    public async Task Un_medico_no_se_asigna_dos_veces_en_las_mismas_fechas()
    {
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var otro = (await api.Entrar(Rol.Medico)).Id;
        var empresa = (await Crear()).Id;
        await (await Asignar(empresa, medico, Dia(1, 1), Dia(3, 31))).Leer<EmpresaDetalle>();

        await Asignar(empresa, medico, Dia(3, 31)).Rechaza(HttpStatusCode.BadRequest, "ya está asignado");
        await Asignar(empresa, medico, Dia(5, 2), Dia(5, 1)).Rechaza(HttpStatusCode.BadRequest, "fecha de fin");
        await Asignar(empresa, medico, null).Rechaza(HttpStatusCode.BadRequest, "ya está asignado");
        await (await Asignar(empresa, otro, Dia(1, 1))).Leer<EmpresaDetalle>();
        var final = await (await Asignar(empresa, medico, Dia(4, 1))).Leer<EmpresaDetalle>();

        Assert.Equal(3, final.Medicos.Count);
    }

    [Fact]
    public async Task Sin_fechas_el_medico_atiende_siempre_y_puede_ser_titular()
    {
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var empresa = (await Crear()).Id;

        var asignado = (await (await Asignar(empresa, medico, null)).Leer<EmpresaDetalle>()).Medicos.Single();
        var conOrden = await (await Ordenar(empresa, "OS-1", medico, Dia(1, 1))).Leer<EmpresaDetalle>();

        Assert.Null(asignado.Desde);
        Assert.Null(asignado.Hasta);
        Assert.Equal(medico, conOrden.Ordenes.Single().Titular?.Id);
    }

    [Fact]
    public async Task Los_medicos_salen_por_nombre_y_luego_por_fecha()
    {
        var empresa = (await Crear()).Id;
        var (zoe, ana) = ((await api.Entrar(Rol.Medico)).Id, (await api.Entrar(Rol.Medico)).Id);
        await api.ConBase(db => db.Usuarios.Where(u => u.Id == zoe).ExecuteUpdateAsync(c => c.SetProperty(u => u.Nombre, "Zoe")));
        await api.ConBase(db => db.Usuarios.Where(u => u.Id == ana).ExecuteUpdateAsync(c => c.SetProperty(u => u.Nombre, "Ana")));

        await Asignar(empresa, zoe, Dia(1, 1));
        await Asignar(empresa, ana, Dia(5, 1));
        var final = await (await Asignar(empresa, ana, Dia(1, 1), Dia(2, 28))).Leer<EmpresaDetalle>();

        Assert.Equal([("Ana", Dia(1, 1)), ("Ana", Dia(5, 1)), ("Zoe", Dia(1, 1))], final.Medicos.Select(m => (m.Medico.Nombre, m.Desde)));
    }

    [Fact]
    public async Task Se_corrigen_las_fechas_y_se_quita_una_asignacion()
    {
        var (empresa, _) = await CrearConTitular();
        var ruta = $"/api/empresas/{empresa.Id}/medicos/{empresa.Medicos.Single().Id}";

        var corregida = await (await _admin.PutAsJsonAsync(ruta, new AsignacionDatos(null, Dia(2, 1), Dia(6, 30)))).Leer<EmpresaDetalle>();
        Assert.Equal((Dia(2, 1), Dia(6, 30)), (corregida.Medicos.Single().Desde, corregida.Medicos.Single().Hasta));

        Assert.Empty((await (await _admin.DeleteAsync(ruta)).Leer<EmpresaDetalle>()).Medicos);
    }

    // --- Órdenes de servicio

    [Fact]
    public async Task La_orden_guarda_numero_fechas_y_titular()
    {
        var (empresa, titular) = await CrearConTitular();

        var orden = (await (await Ordenar(empresa.Id, " OS-1 ", titular, Dia(1, 1), Dia(12, 31))).Leer<EmpresaDetalle>()).Ordenes.Single();

        Assert.Equal(("OS-1", Dia(1, 1), Dia(12, 31)), (orden.Numero, orden.FechaContratacion, orden.FechaFin));
        Assert.Equal(new MedicoDto(titular, "Persona de prueba", true), orden.Titular);
    }

    [Fact]
    public async Task Una_empresa_puede_tener_varias_ordenes_a_la_vez()
    {
        var (empresa, titular) = await CrearConTitular();
        await (await Ordenar(empresa.Id, "OS-1", titular, Dia(1, 1))).Leer<EmpresaDetalle>();

        var conDos = await (await Ordenar(empresa.Id, "OS-2", titular, Dia(7, 1))).Leer<EmpresaDetalle>();

        Assert.Equal(["OS-2", "OS-1"], conDos.Ordenes.Select(o => o.Numero));
    }

    [Fact]
    public async Task Al_corregir_una_orden_se_revisan_las_mismas_reglas()
    {
        var (empresa, titular) = await CrearConTitular();
        var ajeno = (await api.Entrar(Rol.Medico)).Id;
        await (await Ordenar(empresa.Id, "OS-1", titular, Dia(1, 1), Dia(6, 30))).Leer<EmpresaDetalle>();
        var segunda = (await (await Ordenar(empresa.Id, "OS-2", titular, Dia(7, 1))).Leer<EmpresaDetalle>()).Ordenes[0];
        Task<HttpResponseMessage> Corregir(string numero, DateOnly desde, int medico) =>
            _admin.PutAsJsonAsync($"/api/empresas/{empresa.Id}/ordenes/{segunda.Id}", new OrdenDatos(numero, desde, null, medico));

        await Corregir("OS-1", Dia(7, 1), titular).Rechaza(HttpStatusCode.Conflict, "OS-1");
        await Corregir("OS-2", Dia(7, 1), ajeno).Rechaza(HttpStatusCode.BadRequest, "titular");

        Assert.Equivalent(segunda, (await (await _admin.GetAsync($"/api/empresas/{empresa.Id}")).Leer<EmpresaDetalle>()).Ordenes[0], strict: true);
    }

    [Fact]
    public async Task El_numero_y_la_fecha_de_la_orden_son_obligatorios_y_el_numero_no_se_repite_en_la_empresa()
    {
        var (empresa, titular) = await CrearConTitular();
        var (otra, otroTitular) = await CrearConTitular();
        await (await Ordenar(empresa.Id, "OS-1", titular, Dia(1, 1), Dia(6, 30))).Leer<EmpresaDetalle>();

        await Ordenar(empresa.Id, "os-1", titular, Dia(7, 1)).Rechaza(HttpStatusCode.Conflict, "OS-1");
        await Ordenar(empresa.Id, " ", titular, Dia(7, 1)).Rechaza(HttpStatusCode.BadRequest, "número de orden");
        await Ordenar(empresa.Id, "OS-2", titular, null).Rechaza(HttpStatusCode.BadRequest, "fecha de contratación");
        Assert.Equal(HttpStatusCode.OK, (await Ordenar(otra.Id, "OS-1", otroTitular, Dia(1, 1))).StatusCode);
    }

    [Fact]
    public async Task El_titular_debe_estar_asignado_hasta_que_termine_la_orden()
    {
        var (empresa, titular) = await CrearConTitular();
        var ajeno = (await api.Entrar(Rol.Medico)).Id;
        var asignacion = $"/api/empresas/{empresa.Id}/medicos/{empresa.Medicos.Single().Id}";

        await Ordenar(empresa.Id, "OS-1", ajeno, Dia(1, 1)).Rechaza(HttpStatusCode.BadRequest, "titular");
        await (await Ordenar(empresa.Id, "OS-1", titular, Dia(1, 1), Dia(6, 30))).Leer<EmpresaDetalle>();

        await _admin.DeleteAsync(asignacion).Rechaza(HttpStatusCode.BadRequest, "titular");
        await _admin.PutAsJsonAsync(asignacion, new AsignacionDatos(null, Dia(1, 1), Dia(6, 29))).Rechaza(HttpStatusCode.BadRequest, "titular");
        await _admin.PutAsJsonAsync(asignacion, new AsignacionDatos(null, Dia(7, 1), null)).Rechaza(HttpStatusCode.BadRequest, "titular");
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(asignacion, new AsignacionDatos(null, Dia(1, 1), Dia(6, 30)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync(asignacion, new AsignacionDatos(null, Dia(6, 30), null))).StatusCode);
    }

    [Fact]
    public async Task Se_puede_cambiar_al_titular_a_mitad_de_la_orden()
    {
        var (empresa, primero) = await CrearConTitular();
        var segundo = (await api.Entrar(Rol.Medico)).Id;
        var orden = (await (await Ordenar(empresa.Id, "OS-1", primero, Dia(1, 1), Dia(12, 31))).Leer<EmpresaDetalle>()).Ordenes.Single();
        await (await Asignar(empresa.Id, segundo, Dia(6, 1))).Leer<EmpresaDetalle>();

        var cambiada = await (await _admin.PutAsJsonAsync($"/api/empresas/{empresa.Id}/ordenes/{orden.Id}", new OrdenDatos("OS-1", Dia(1, 1), Dia(12, 31), segundo))).Leer<EmpresaDetalle>();

        Assert.Equal(segundo, cambiada.Ordenes.Single().Titular?.Id);
    }

    [Fact]
    public async Task La_lista_muestra_las_ordenes_vigentes_y_sus_titulares()
    {
        var (empresa, titular) = await CrearConTitular();
        var ayer = Hoy.AddDays(-1);
        await api.ConBase(db => db.Set<Asignacion>().Where(a => a.EmpresaId == empresa.Id).ExecuteUpdateAsync(c => c.SetProperty(a => a.Desde, Hoy.AddYears(-2))));
        async Task<EmpresaResumen> Resumen() => (await (await _admin.GetAsync("/api/empresas")).Leer<List<EmpresaResumen>>()).Single(e => e.Id == empresa.Id);

        await (await Ordenar(empresa.Id, "VIEJA", titular, Hoy.AddYears(-1), ayer)).Leer<EmpresaDetalle>();
        await (await Ordenar(empresa.Id, "FUTURA", titular, Hoy.AddDays(1))).Leer<EmpresaDetalle>();
        Assert.Empty((await Resumen()).OrdenesVigentes);

        // Empieza y termina hoy: los dos extremos cuentan.
        await (await Ordenar(empresa.Id, "DE HOY", titular, Hoy, Hoy)).Leer<EmpresaDetalle>();
        await (await Ordenar(empresa.Id, "ABIERTA", titular, ayer)).Leer<EmpresaDetalle>();
        await (await Ordenar(empresa.Id, "SIN TITULAR", null, ayer)).Leer<EmpresaDetalle>();
        Assert.Equal([new OrdenVigenteDto("ABIERTA", "Persona de prueba"), new OrdenVigenteDto("DE HOY", "Persona de prueba"), new OrdenVigenteDto("SIN TITULAR", null)], (await Resumen()).OrdenesVigentes);
    }

    [Fact]
    public async Task Las_ordenes_se_pueden_crear_antes_que_los_medicos_y_el_titular_se_elige_despues()
    {
        var empresa = (await Crear()).Id;
        var medico = (await api.Entrar(Rol.Medico)).Id;

        var orden = (await (await Ordenar(empresa, "OS-1", null, Dia(1, 1))).Leer<EmpresaDetalle>()).Ordenes.Single();
        Assert.Null(orden.Titular);

        await (await Asignar(empresa, medico, null)).Leer<EmpresaDetalle>();
        Task<HttpResponseMessage> Nombrar(int? titular) => _admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{orden.Id}", new OrdenDatos("OS-1", Dia(1, 1), null, titular));
        Assert.Equal(medico, (await (await Nombrar(medico)).Leer<EmpresaDetalle>()).Ordenes.Single().Titular?.Id);
        Assert.Null((await (await Nombrar(null)).Leer<EmpresaDetalle>()).Ordenes.Single().Titular);
    }

    [Fact]
    public async Task Un_medico_atiende_todas_las_ordenes_o_solo_las_que_se_elijan()
    {
        var empresa = (await Crear()).Id;
        var (todas, algunas) = ((await api.Entrar(Rol.Medico)).Id, (await api.Entrar(Rol.Medico)).Id);
        foreach (var numero in new[] { "OS-1", "OS-2", "OS-3" }) await (await Ordenar(empresa, numero, null, Dia(1, 1))).Leer<EmpresaDetalle>();
        var ordenes = (await (await _admin.GetAsync($"/api/empresas/{empresa}")).Leer<EmpresaDetalle>()).Ordenes.ToDictionary(o => o.Numero, o => o.Id);

        await (await Asignar(empresa, todas, null)).Leer<EmpresaDetalle>();
        var creada = await (await Asignar(empresa, algunas, null, null, ordenes["OS-3"], ordenes["OS-1"])).Leer<EmpresaDetalle>();
        AsignacionDto De(EmpresaDetalle e, int medico) => e.Medicos.Single(m => m.Medico.Id == medico);
        Assert.Empty(De(creada, todas).Ordenes);
        Assert.Equal(new[] { ordenes["OS-1"], ordenes["OS-3"] }.Order(), De(creada, algunas).Ordenes.Order());

        Task<HttpResponseMessage> Cambiar(params int[]? elegidas) =>
            _admin.PutAsJsonAsync($"/api/empresas/{empresa}/medicos/{De(creada, algunas).Id}", new AsignacionDatos(null, null, null, elegidas));
        Assert.Equal([ordenes["OS-2"]], De(await (await Cambiar(ordenes["OS-2"])).Leer<EmpresaDetalle>(), algunas).Ordenes);
        Assert.Empty(De(await (await Cambiar(null)).Leer<EmpresaDetalle>(), algunas).Ordenes);
    }

    [Fact]
    public async Task Solo_se_eligen_ordenes_de_la_misma_empresa()
    {
        var (empresa, otra) = ((await Crear()).Id, (await Crear()).Id);
        var medico = (await api.Entrar(Rol.Medico)).Id;
        var ajena = (await (await Ordenar(otra, "OS-1", null, Dia(1, 1))).Leer<EmpresaDetalle>()).Ordenes.Single().Id;

        await Asignar(empresa, medico, null, null, ajena).Rechaza(HttpStatusCode.BadRequest, "no es de esta empresa");
    }

    [Fact]
    public async Task El_titular_debe_atender_su_orden()
    {
        var empresa = (await Crear()).Id;
        var medico = (await api.Entrar(Rol.Medico)).Id;
        await (await Ordenar(empresa, "OS-1", null, Dia(1, 1))).Leer<EmpresaDetalle>();
        var ordenes = (await (await Ordenar(empresa, "OS-2", null, Dia(1, 1))).Leer<EmpresaDetalle>()).Ordenes.ToDictionary(o => o.Numero, o => o.Id);
        var asignacion = (await (await Asignar(empresa, medico, null, null, ordenes["OS-1"])).Leer<EmpresaDetalle>()).Medicos.Single().Id;
        Task<HttpResponseMessage> Nombrar(string numero) => _admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{ordenes[numero]}", new OrdenDatos(numero, Dia(1, 1), null, medico));

        await Nombrar("OS-2").Rechaza(HttpStatusCode.BadRequest, "OS-2");
        await (await Nombrar("OS-1")).Leer<EmpresaDetalle>();
        await _admin.PutAsJsonAsync($"/api/empresas/{empresa}/medicos/{asignacion}", new AsignacionDatos(null, null, null, [ordenes["OS-2"]])).Rechaza(HttpStatusCode.BadRequest, "OS-1");
    }

    [Theory]
    [InlineData("orden")]
    [InlineData("datos")]
    [InlineData("logo")]
    public async Task Dos_cambios_a_la_vez_no_se_pisan(string que)
    {
        var (empresa, titular) = await CrearConTitular();
        await _admin.PutAsync($"/api/empresas/{empresa.Id}/logo", Archivo(Png));

        await api.ConBase(async una => await api.ConBase(async otra =>
        {
            var (a, b) = (await Cargar(una), await Cargar(otra));
            Cambiar(a, "A");
            Cambiar(b, "B");

            await una.SaveChangesAsync();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => otra.SaveChangesAsync());
        }));

        Task<Empresa> Cargar(DbContext db) => db.Set<Empresa>()
            .Include(e => e.Ordenes).Include(e => e.Asignaciones).Include(e => e.Logo).SingleAsync(e => e.Id == empresa.Id);

        void Cambiar(Empresa e, string valor)
        {
            if (que == "orden") e.AgregarOrden(valor, new Periodo(Dia(1, 1), null), titular);
            else if (que == "datos") e.Corregir(new EmpresaDatos(empresa.Ruc, valor).Leer(), activa: true);
            else e.PonerLogo([.. Jpg, (byte)valor[0]]);
        }
    }

    // --- Logo

    private static MultipartFormDataContent Archivo(byte[] contenido, string nombre = "logo.png") => new()
    {
        { new ByteArrayContent(contenido) { Headers = { ContentType = new MediaTypeHeaderValue("image/png") } }, "archivo", nombre }
    };

    [Fact]
    public async Task El_logo_se_guarda_y_se_reemplaza()
    {
        var ruta = $"/api/empresas/{(await Crear()).Id}/logo";

        foreach (var (imagen, tipo) in new[] { (Png, "image/png"), (Jpg, "image/jpeg") })
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _admin.PutAsync(ruta, Archivo(imagen))).StatusCode);
            var guardado = await _admin.GetAsync(ruta);
            Assert.Equal(tipo, guardado.Content.Headers.ContentType?.MediaType);
            Assert.Equal(imagen, await guardado.Content.ReadAsByteArrayAsync());
        }

        var empresa = await (await _admin.GetAsync(ruta.Replace("/logo", ""))).Leer<EmpresaDetalle>();
        var sinLogo = await Crear();
        var lista = await (await _admin.GetAsync("/api/empresas")).Leer<List<EmpresaResumen>>();
        Assert.True(empresa.TieneLogo);
        Assert.True(lista.Single(e => e.Id == empresa.Id).TieneLogo);
        Assert.False(lista.Single(e => e.Id == sinLogo.Id).TieneLogo);
    }

    [Fact]
    public async Task El_logo_debe_ser_una_imagen_de_hasta_1_MB()
    {
        var ruta = $"/api/empresas/{(await Crear()).Id}/logo";
        byte[] DeLargo(int largo) { var bytes = new byte[largo]; Png.CopyTo(bytes, 0); return bytes; }

        await _admin.PutAsync(ruta, Archivo("<svg onload=alert(1)>"u8.ToArray())).Rechaza(HttpStatusCode.BadRequest, "PNG o JPG");
        await _admin.PutAsync(ruta, Archivo([])).Rechaza(HttpStatusCode.BadRequest, "PNG o JPG");
        await _admin.PutAsync(ruta, Archivo(DeLargo(1024 * 1024 + 1))).Rechaza(HttpStatusCode.BadRequest, "1 MB");
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PutAsync(ruta, Archivo(DeLargo(1024 * 1024)))).StatusCode);
    }
}

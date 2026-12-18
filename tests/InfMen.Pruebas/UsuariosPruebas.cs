using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Empresas;
using InfMen.Api.Sesion;
using InfMen.Api.Usuarios;
using InfMen.Dominio.Usuarios;

namespace InfMen.Pruebas;

public sealed class UsuariosPruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>, IAsyncLifetime
{
    private HttpClient _admin = null!;

    public async Task InitializeAsync() => _admin = await api.ClienteDe(ApiDePrueba.Admin.Correo);
    public Task DisposeAsync() => Task.CompletedTask;

    private static string CorreoNuevo() => $"{Guid.NewGuid():N}@infmen.test";

    private static UsuarioNuevo Medico(string? correo = null) => new("Ana Ruiz", correo ?? CorreoNuevo(), Rol.Medico, "012345", ApiDePrueba.Clave);

    private async Task<UsuarioDetalle> Crear(UsuarioNuevo? datos = null) =>
        await (await _admin.PostAsJsonAsync("/api/usuarios", datos ?? Medico(), Json.Opciones)).Leer<UsuarioDetalle>();

    private Task<HttpResponseMessage> Entrar(string correo, string clave) =>
        api.CreateClient().PostAsJsonAsync("/api/sesion", new { correo, clave });

    [Fact]
    public async Task Un_usuario_creado_aparece_en_la_lista_y_puede_entrar()
    {
        var creado = await Crear();
        var lista = await (await _admin.GetAsync("/api/usuarios")).Leer<List<UsuarioDetalle>>();

        Assert.Equal(new UsuarioDetalle(creado.Id, "Ana Ruiz", creado.Correo, Rol.Medico, "012345", true), creado);
        Assert.Contains(creado, lista);
        Assert.Equal(lista.Select(u => u.Nombre).Order(StringComparer.Ordinal), lista.Select(u => u.Nombre));
        await api.ClienteDe(creado.Correo);
    }

    [Theory]
    [InlineData(Rol.Medico)]
    [InlineData(Rol.Supervisor)]
    public async Task Solo_el_administrador_maneja_usuarios(Rol rol)
    {
        var (id, cliente) = await api.Entrar(rol);

        await cliente.GetAsync("/api/usuarios").Rechaza(HttpStatusCode.Forbidden);
        await cliente.PostAsJsonAsync("/api/usuarios", Medico(), Json.Opciones).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PutAsJsonAsync($"/api/usuarios/{id}", new UsuarioCambios("X", CorreoNuevo(), null, true)).Rechaza(HttpStatusCode.Forbidden);
        await cliente.PutAsJsonAsync($"/api/usuarios/{id}/clave", new ClaveNueva(ApiDePrueba.Clave)).Rechaza(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(Rol.Supervisor)]
    [InlineData(Rol.Administrador)]
    public async Task Quien_carga_empresas_crea_medicos_y_solo_medicos(Rol rol)
    {
        var (_, cliente) = await api.Entrar(rol);
        var correo = CorreoNuevo();
        Task<HttpResponseMessage> CrearMedico(string conCorreo, string clave) =>
            cliente.PostAsJsonAsync("/api/medicos", new { nombre = "Rosa Quispe", correo = conCorreo, colegiatura = "CMP-9", clave, rol = "Administrador" });

        var medico = await (await CrearMedico(correo, ApiDePrueba.Clave)).Leer<MedicoDto>();

        Assert.Equal(new MedicoDto(medico.Id, "Rosa Quispe", true), medico);
        var lista = await (await _admin.GetAsync("/api/usuarios")).Leer<List<UsuarioDetalle>>();
        Assert.Equal(new UsuarioDetalle(medico.Id, "Rosa Quispe", correo, Rol.Medico, "CMP-9", true), lista.Single(u => u.Id == medico.Id));
        await api.ClienteDe(correo);
        await CrearMedico(correo, ApiDePrueba.Clave).Rechaza(HttpStatusCode.Conflict, correo);
        await CrearMedico(CorreoNuevo(), "corta").Rechaza(HttpStatusCode.BadRequest, "12 caracteres");
    }

    [Fact]
    public async Task Un_medico_no_crea_medicos()
    {
        var (_, cliente) = await api.Entrar(Rol.Medico);
        await cliente.PostAsJsonAsync("/api/medicos", new { nombre = "X", correo = CorreoNuevo(), clave = ApiDePrueba.Clave }).Rechaza(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Rechaza_datos_incompletos_o_incorrectos()
    {
        async Task Falla(object datos, string mensaje) =>
            await _admin.PostAsJsonAsync("/api/usuarios", datos, Json.Opciones).Rechaza(HttpStatusCode.BadRequest, mensaje);

        await Falla(Medico() with { Nombre = " " }, "nombre");
        await Falla(Medico() with { Correo = "x" }, "correo");
        await Falla(Medico() with { Rol = null }, "rol");
        await Falla(Medico() with { Clave = "corta" }, "12 caracteres");
        await Falla(Medico() with { Clave = null }, "12 caracteres");
        await Falla(Medico() with { Rol = Rol.Supervisor }, "colegiatura");
        await Falla(Medico() with { Colegiatura = new string('1', 21) }, "la colegiatura admite hasta 20");
        await Falla(new { nombre = "X", correo = CorreoNuevo(), rol = 2, clave = ApiDePrueba.Clave }, "formato");
        await Falla(new { nombre = "X", correo = CorreoNuevo(), rol = "Dios", clave = ApiDePrueba.Clave }, "formato");
    }

    [Fact]
    public async Task No_se_repite_el_correo()
    {
        var (uno, otro) = (await Crear(), await Crear());

        await _admin.PostAsJsonAsync("/api/usuarios", Medico(uno.Correo.ToUpperInvariant()), Json.Opciones).Rechaza(HttpStatusCode.Conflict, "correo");
        await _admin.PutAsJsonAsync($"/api/usuarios/{otro.Id}", new UsuarioCambios("X", uno.Correo, null, true)).Rechaza(HttpStatusCode.Conflict, "correo");
    }

    [Fact]
    public async Task Se_corrigen_sus_datos_y_se_desactiva()
    {
        var usuario = await Crear();
        var correo = CorreoNuevo();

        var corregido = await (await _admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}", new UsuarioCambios("Ana R.", correo, null, true))).Leer<UsuarioDetalle>();
        Assert.Equal(new UsuarioDetalle(usuario.Id, "Ana R.", correo, Rol.Medico, null, true), corregido);
        Assert.Contains(corregido, await (await _admin.GetAsync("/api/usuarios")).Leer<List<UsuarioDetalle>>());
        Assert.Equal(HttpStatusCode.OK, (await Entrar(correo, ApiDePrueba.Clave)).StatusCode);

        await _admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}", new UsuarioCambios("Ana R.", correo, null, false));
        await Entrar(correo, ApiDePrueba.Clave).Rechaza(HttpStatusCode.Unauthorized);
        await _admin.PutAsJsonAsync("/api/usuarios/999999", new UsuarioCambios("X", CorreoNuevo(), null, true)).Rechaza(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task El_administrador_no_puede_desactivarse_a_si_mismo()
    {
        var yo = (await (await _admin.GetAsync("/api/usuarios")).Leer<List<UsuarioDetalle>>()).Single(u => u.Correo == ApiDePrueba.Admin.Correo);

        await _admin.PutAsJsonAsync($"/api/usuarios/{yo.Id}", new UsuarioCambios(yo.Nombre, yo.Correo, null, false)).Rechaza(HttpStatusCode.BadRequest, "tu propia cuenta");
        Assert.Equal(HttpStatusCode.OK, (await _admin.PutAsJsonAsync($"/api/usuarios/{yo.Id}", new UsuarioCambios(yo.Nombre, yo.Correo, null, true))).StatusCode);
    }

    [Fact]
    public async Task El_administrador_repone_una_clave_olvidada()
    {
        var usuario = await Crear();

        await _admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/clave", new ClaveNueva("corta")).Rechaza(HttpStatusCode.BadRequest, "12 caracteres");
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PutAsJsonAsync($"/api/usuarios/{usuario.Id}/clave", new ClaveNueva("una-clave-repuesta"))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Entrar(usuario.Correo, "una-clave-repuesta")).StatusCode);
        await Entrar(usuario.Correo, ApiDePrueba.Clave).Rechaza(HttpStatusCode.Unauthorized);
        await _admin.PutAsJsonAsync("/api/usuarios/999999/clave", new ClaveNueva("una-clave-repuesta")).Rechaza(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Cada_uno_cambia_su_clave_si_sabe_la_actual()
    {
        var usuario = await Crear();
        var cliente = await api.ClienteDe(usuario.Correo);

        await cliente.PutAsJsonAsync("/api/sesion/clave", new CambioDeClave("no-es-la-actual", "una-clave-distinta")).Rechaza(HttpStatusCode.BadRequest, "clave actual");
        await cliente.PutAsJsonAsync("/api/sesion/clave", new CambioDeClave(ApiDePrueba.Clave, "corta")).Rechaza(HttpStatusCode.BadRequest, "12 caracteres");
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.PutAsJsonAsync("/api/sesion/clave", new CambioDeClave(ApiDePrueba.Clave, "una-clave-distinta"))).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await Entrar(usuario.Correo, "una-clave-distinta")).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using InfMen.Api.Datos;
using InfMen.Api.Sesion;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace InfMen.Pruebas;

public sealed class SesionPruebas(ApiDePrueba api) : IClassFixture<ApiDePrueba>
{
    private Task<HttpResponseMessage> Entrar(string? correo, string? clave) =>
        api.CreateClient().PostAsJsonAsync("/api/sesion", new { correo, clave });

    [Theory]
    [InlineData(Rol.Medico)]
    [InlineData(Rol.Supervisor)]
    [InlineData(Rol.Administrador)]
    public async Task Cada_rol_entra_y_el_sistema_lo_reconoce(Rol rol)
    {
        var correo = $"{rol}@infmen.test".ToLowerInvariant();
        await api.CrearUsuario(correo, rol);

        var cliente = await api.ClienteDe(correo);
        var yo = await cliente.GetFromJsonAsync<UsuarioDto>("/api/sesion", Json.Opciones);

        Assert.Equal(new UsuarioDto("Persona de prueba", correo, rol), yo);
    }

    [Fact]
    public async Task El_correo_no_distingue_mayusculas_ni_espacios()
    {
        var respuesta = await Entrar("  ADMIN@InfMen.test ", ApiDePrueba.Clave);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("admin@infmen.test", "otra-clave-cualquiera")]
    [InlineData("nadie@infmen.test", ApiDePrueba.Clave)]
    [InlineData("esto no es un correo", ApiDePrueba.Clave)]
    [InlineData(null, null)]
    public async Task Con_datos_incorrectos_responde_lo_mismo_sin_dar_pistas(string? correo, string? clave)
    {
        var respuesta = await Entrar(correo, clave);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Contains("Correo o clave incorrectos", await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Al_desactivar_a_alguien_pierde_el_acceso_de_inmediato()
    {
        await api.CrearUsuario("se-va@infmen.test", Rol.Medico);
        var cliente = await api.ClienteDe("se-va@infmen.test");

        await api.ConBase(db => db.Usuarios.Where(u => u.Correo == Correo.Crear("se-va@infmen.test"))
            .ExecuteUpdateAsync(c => c.SetProperty(u => u.Activo, false)));

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/catalogo")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar("se-va@infmen.test", ApiDePrueba.Clave)).StatusCode);
    }

    [Fact]
    public async Task Un_token_alterado_no_sirve()
    {
        var cliente = await api.ClienteDe(ApiDePrueba.Admin.Correo);
        var token = cliente.DefaultRequestHeaders.Authorization!.Parameter!;
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token[..^6] + "AAAAAA");

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/sesion")).StatusCode);
    }

    [Fact]
    public async Task No_se_aceptan_dos_usuarios_con_el_mismo_correo()
    {
        await api.CrearUsuario("repetido@infmen.test", Rol.Medico);
        await Assert.ThrowsAsync<DbUpdateException>(() => api.CrearUsuario("REPETIDO@infmen.test", Rol.Medico));
    }

    [Fact]
    public async Task La_carga_inicial_no_crea_un_segundo_administrador()
    {
        await api.CargarDatosIniciales(new AdminInicial("Otro", "otro@infmen.test", ApiDePrueba.Clave));
        Assert.Equal(HttpStatusCode.Unauthorized, (await Entrar("otro@infmen.test", ApiDePrueba.Clave)).StatusCode);
    }

    [Theory]
    [InlineData("", "a@infmen.test", ApiDePrueba.Clave, "nombre")]
    [InlineData("Admin", "no es un correo", ApiDePrueba.Clave, "no es un correo válido")]
    [InlineData("Admin", "a@infmen.test", "11-letras..", "al menos 12 caracteres")]
    public async Task Un_primer_administrador_mal_configurado_se_rechaza_y_dice_por_que(string nombre, string correo, string clave, string mensaje)
    {
        await using var propia = new ApiDePrueba();
        await propia.InitializeAsync();
        await propia.ConBase(db => db.Usuarios.ExecuteDeleteAsync());

        var error = await Assert.ThrowsAsync<ReglaIncumplidaException>(
            () => propia.CargarDatosIniciales(new AdminInicial(nombre, correo, clave)));
        Assert.Contains(mensaje, error.Message);
    }

    [Fact]
    public async Task Una_clave_del_largo_minimo_sirve_para_el_primer_administrador()
    {
        await using var propia = new ApiDePrueba();
        await propia.InitializeAsync();
        await propia.ConBase(db => db.Usuarios.ExecuteDeleteAsync());

        await propia.CargarDatosIniciales(new AdminInicial("Admin", "a@infmen.test", "12-letras..."));

        await propia.ConBase(async db => Assert.Equal(Rol.Administrador, (await db.Usuarios.SingleAsync()).Rol));
    }

    [Theory]
    [InlineData(7, HttpStatusCode.OK)]
    [InlineData(9, HttpStatusCode.Unauthorized)]
    public async Task La_sesion_dura_ocho_horas(int horasDesdeQueEntro, HttpStatusCode esperado)
    {
        Usuario admin = null!;
        await api.ConBase(async db => admin = await db.Usuarios.SingleAsync(u => u.Rol == Rol.Administrador && u.Nombre == "Admin"));
        var entrada = new RelojFijo(DateTimeOffset.UtcNow.AddHours(-horasDesdeQueEntro));
        var emisor = new EmisorDeToken(api.Services.GetRequiredService<IOptions<SesionOpciones>>(), entrada);

        var (token, vence) = emisor.Emitir(admin);
        var cliente = api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);

        Assert.Equal(entrada.GetUtcNow().AddHours(8), vence);
        Assert.Equal(esperado, (await cliente.GetAsync("/api/sesion")).StatusCode);
    }

    private sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => ahora;
    }
}

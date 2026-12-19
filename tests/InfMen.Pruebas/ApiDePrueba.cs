using System.Net.Http.Headers;
using System.Net.Http.Json;
using InfMen.Api.Datos;
using InfMen.Api.Reportes;
using InfMen.Api.Sesion;
using InfMen.Dominio.Usuarios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace InfMen.Pruebas;

/// <summary>
/// La API completa, con una base SQLite propia de cada instancia: en memoria o, si se indica, en un archivo.
/// Con la variable INFMEN_PRUEBAS_POSTGRES, cada instancia crea y borra su base en ese PostgreSQL. Lo usa probar-con-postgres.sh.
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Clave = "clave-de-prueba-123";
    public static readonly AdminInicial Admin = new("Admin", "admin@infmen.test", Clave);

    private static readonly CifradorDeClaves Cifrador = new();
    private static readonly string? Servidor = Environment.GetEnvironmentVariable("INFMEN_PRUEBAS_POSTGRES");
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly string _base = $"prueba_{Guid.NewGuid():N}";
    private bool _cerrada;

    /// <summary>Para atender varios pedidos a la vez, como en la demostración: la base en memoria usa una sola conexión.</summary>
    public string? Archivo { get; init; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Pruebas");
        builder.UseSetting("Sesion:Clave", "clave-de-firma-solo-para-las-pruebas");
        builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IDbContextOptionsConfiguration<InfMenDb>>();
            servicios.RemoveAll<DbContextOptions<InfMenDb>>();
            servicios.AddDbContext<InfMenDb>(ElegirBase);
            // Cada prueba abre el mes cuando le toca.
            servicios.Remove(servicios.Single(s => s.ImplementationType == typeof(AperturaAutomatica)));
        });
    }

    private void ElegirBase(DbContextOptionsBuilder opciones)
    {
        if (Archivo is not null) opciones.UseSqlite($"Data Source={Archivo}");
        else if (Servidor is not null) opciones.UseNpgsql($"{Servidor};Database={_base};Maximum Pool Size=10");
        else opciones.UseSqlite(_conexion);
    }

    public async Task InitializeAsync()
    {
        await _conexion.OpenAsync();
        await ConBase(db => db.Database.EnsureCreatedAsync());
        await CargarDatosIniciales();
    }

    public Task CargarDatosIniciales(AdminInicial? admin = null) =>
        ConBase(db => CargaInicial.EjecutarAsync(db, Cifrador, admin ?? Admin));

    public async Task ConBase(Func<InfMenDb, Task> accion)
    {
        await using var ambito = Services.CreateAsyncScope();
        await accion(ambito.ServiceProvider.GetRequiredService<InfMenDb>());
    }

    public async Task<int> CrearUsuario(string correo, Rol rol)
    {
        var usuario = new Usuario("Persona de prueba", Correo.Crear(correo), rol, Cifrador.Cifrar(Clave));
        await ConBase(db =>
        {
            db.Add(usuario);
            return db.SaveChangesAsync();
        });
        return usuario.Id;
    }

    /// <summary>Un usuario nuevo de ese rol, con su sesión ya iniciada.</summary>
    public async Task<(int Id, HttpClient Cliente)> Entrar(Rol rol)
    {
        var correo = $"{Guid.NewGuid():N}@infmen.test";
        return (await CrearUsuario(correo, rol), await ClienteDe(correo));
    }

    public async Task<HttpClient> ClienteDe(string correo, string clave = Clave)
    {
        var cliente = CreateClient();
        var respuesta = await cliente.PostAsJsonAsync("/api/sesion", new { correo, clave });
        respuesta.EnsureSuccessStatusCode();
        var sesion = await respuesta.Content.ReadFromJsonAsync<SesionIniciada>(Json.Opciones);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion!.Token);
        return cliente;
    }

    /// <summary>xUnit la cierra por aquí; una prueba con «await using», por la de abajo.</summary>
    Task IAsyncLifetime.DisposeAsync() => DisposeAsync().AsTask();

    public override async ValueTask DisposeAsync()
    {
        if (_cerrada) return;
        _cerrada = true;
        await ConBase(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
        await _conexion.DisposeAsync();
    }
}

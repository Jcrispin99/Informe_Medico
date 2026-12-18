using InfMen.Api.Sesion;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Datos;

/// <summary>El comando «preparar-bd»: crea o actualiza las tablas y carga los datos iniciales.</summary>
public static class PreparacionDeBase
{
    public static async Task EjecutarAsync(WebApplication app)
    {
        await using var ambito = app.Services.CreateAsyncScope();
        var db = ambito.ServiceProvider.GetRequiredService<InfMenDb>();
        var admin = app.Configuration.GetSection("AdminInicial").Get<AdminInicial>() ?? new AdminInicial();

        await db.Database.MigrateAsync();
        await CargaInicial.EjecutarAsync(db, app.Services.GetRequiredService<CifradorDeClaves>(), admin);
        Console.WriteLine("Base de datos lista.");
    }
}

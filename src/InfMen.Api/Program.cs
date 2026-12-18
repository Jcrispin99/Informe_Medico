using System.Text.Json.Serialization;
using InfMen.Api.Catalogo;
using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Api.Empresas;
using InfMen.Api.Reportes;
using InfMen.Api.Sesion;
using InfMen.Api.Usuarios;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<InfMenDb>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("InfMen")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:InfMen. Ver README.md.")));
builder.Services.AddSesion();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true); // Que lo responda ManejadorDeErrores, igual en todo entorno.
builder.Services.AddExceptionHandler<ManejadorDeErrores>();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<Calendario>();
builder.Services.AddHostedService<AperturaAutomatica>();
builder.Services.AddDocumentacion();

var app = builder.Build();

if (args.Contains("preparar-bd"))
{
    await PreparacionDeBase.EjecutarAsync(app);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSitioWeb();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapDocumentacion();
}

app.MapSesion();
app.MapCatalogo();
app.MapEmpresas();
app.MapUsuarios();
app.MapEntregas();
app.MapReportes();

app.Run();

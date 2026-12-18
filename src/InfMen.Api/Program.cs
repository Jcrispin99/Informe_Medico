using System.Text.Json.Serialization;
using InfMen.Api.Catalogo;
using InfMen.Api.Datos;
using InfMen.Api.Sesion;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<InfMenDb>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("InfMen")
    ?? throw new InvalidOperationException("Falta ConnectionStrings:InfMen. Ver README.md.")));
builder.Services.AddSesion();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

if (args.Contains("preparar-bd"))
{
    await PreparacionDeBase.EjecutarAsync(app);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.MapSesion();
app.MapCatalogo();

app.Run();

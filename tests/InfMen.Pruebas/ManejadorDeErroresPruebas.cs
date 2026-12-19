using InfMen.Api.Comun;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InfMen.Pruebas;

/// <summary>Los choques al guardar a la vez no se pueden provocar por la API con SQLite; con PostgreSQL los prueba el script.</summary>
public sealed class ManejadorDeErroresPruebas
{
    private sealed class Respuestas : IProblemDetailsService
    {
        public ProblemDetailsContext? Ultima { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext contexto)
        {
            Ultima = contexto;
            return ValueTask.CompletedTask;
        }

        public async ValueTask<bool> TryWriteAsync(ProblemDetailsContext contexto)
        {
            await WriteAsync(contexto);
            return true;
        }
    }

    private readonly Respuestas _respuestas = new();
    private readonly DefaultHttpContext _http = new();

    private ValueTask<bool> Manejar(Exception error) => new ManejadorDeErrores(_respuestas).TryHandleAsync(_http, error, default);

    [Fact]
    public async Task Un_choque_al_guardar_pide_volver_a_cargar()
    {
        Assert.True(await Manejar(new DbUpdateConcurrencyException()));
        Assert.Equal(409, _http.Response.StatusCode);
        Assert.Contains("Vuelve a cargarlos", _respuestas.Ultima!.ProblemDetails.Title);
    }

    [Fact]
    public async Task Dos_que_crean_lo_mismo_a_la_vez_reciben_que_ya_existe()
    {
        Assert.True(await Manejar(AlGuardar(PostgresErrorCodes.UniqueViolation)));
        Assert.Equal(409, _http.Response.StatusCode);
        Assert.Contains("Ya existe", _respuestas.Ultima!.ProblemDetails.Title);
    }

    private static DbUpdateException AlGuardar(string codigo) => new("", new PostgresException("", "ERROR", "ERROR", codigo));

    [Fact]
    public async Task Un_error_desconocido_no_se_disfraza()
    {
        Assert.False(await Manejar(AlGuardar(PostgresErrorCodes.NotNullViolation)));
        Assert.False(await Manejar(new DbUpdateException("otro problema")));
        Assert.False(await Manejar(new InvalidOperationException()));
        Assert.Null(_respuestas.Ultima);
    }
}

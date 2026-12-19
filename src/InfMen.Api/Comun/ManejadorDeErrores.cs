using InfMen.Dominio.Comun;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InfMen.Api.Comun;

/// <summary>Convierte los errores esperables en una respuesta clara. Los demás siguen como error 500, sin detalles.</summary>
public sealed class ManejadorDeErrores(IProblemDetailsService problemas) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception error, CancellationToken cancelacion)
    {
        if (Traducir(error) is not var (estado, mensaje)) return false;

        http.Response.StatusCode = estado;
        return await problemas.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = { Status = estado, Title = mensaje } });
    }

    private static (int Estado, string Mensaje)? Traducir(Exception error) => error switch
    {
        DuplicadoException => (StatusCodes.Status409Conflict, error.Message),
        ReglaIncumplidaException => (StatusCodes.Status400BadRequest, error.Message),
        BadHttpRequestException pedido => (pedido.StatusCode, "Los datos enviados no tienen el formato correcto."),
        DbUpdateException alGuardar => TraducirAlGuardar(alGuardar),
        _ => null
    };

    /// <summary>Choques entre dos personas que guardan a la vez: las revisiones previas no alcanzan a verlos, la base sí.</summary>
    private static (int Estado, string Mensaje)? TraducirAlGuardar(DbUpdateException error)
    {
        if (error is DbUpdateConcurrencyException)
            return (StatusCodes.Status409Conflict, "Otra persona cambió estos datos al mismo tiempo. Vuelve a cargarlos e inténtalo de nuevo.");
        return error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
            ? (StatusCodes.Status409Conflict, "Ya existe un registro con esos datos.")
            : null;
    }
}

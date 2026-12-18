using InfMen.Dominio.Comun;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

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
        DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Otra persona cambió estos datos al mismo tiempo. Vuelve a cargarlos e inténtalo de nuevo."),
        // 2601 y 2627: dos pedidos a la vez guardaron el mismo RUC o correo, y la base rechazó al segundo.
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } => (StatusCodes.Status409Conflict, "Ya existe un registro con esos datos."),
        _ => null
    };
}

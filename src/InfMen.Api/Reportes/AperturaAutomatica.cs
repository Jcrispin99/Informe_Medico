using InfMen.Api.Comun;
using InfMen.Api.Datos;

namespace InfMen.Api.Reportes;

/// <summary>
/// Abre solo el mes que acaba de terminar. Revisa cada hora en vez de esperar al día 1,
/// para que no importe si el servidor estuvo apagado ese día.
/// </summary>
public sealed class AperturaAutomatica(IServiceScopeFactory ambitos, Calendario calendario, ILogger<AperturaAutomatica> registro) : BackgroundService
{
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromHours(1);

    public async Task AbrirMesAnteriorAsync(CancellationToken cancelacion)
    {
        await using var ambito = ambitos.CreateAsyncScope();
        await ambito.ServiceProvider.GetRequiredService<InfMenDb>().AbrirAsync(calendario.MesPorReportar, usuarioId: null, calendario, cancelacion);
    }

    protected override async Task ExecuteAsync(CancellationToken cancelacion)
    {
        using var reloj = new PeriodicTimer(CadaCuanto);
        do
        {
            try
            {
                await AbrirMesAnteriorAsync(cancelacion);
            }
            catch (Exception error) when (!cancelacion.IsCancellationRequested)
            {
                registro.LogError(error, "No se pudo abrir el mes. Se intentará de nuevo en una hora.");
            }
        } while (await reloj.WaitForNextTickAsync(cancelacion));
    }
}

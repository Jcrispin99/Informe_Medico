using InfMen.Api.Comun;
using InfMen.Api.Datos;

namespace InfMen.Api.Reportes;

/// <summary>
/// Abre sin que nadie lo pida el mes que acaba de terminar y el actual, para llenarlo durante el mes.
/// Revisa cada hora en vez de esperar al día 1: no importa si el servidor estuvo apagado ese día,
/// y una orden o un médico que se cargan tarde entran en la siguiente revisión.
/// </summary>
public sealed class AperturaAutomatica(IServiceScopeFactory ambitos, Calendario calendario, ILogger<AperturaAutomatica> registro) : BackgroundService
{
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromHours(1);

    public async Task AbrirMesesAsync(CancellationToken cancelacion)
    {
        foreach (var mes in new[] { calendario.MesPorReportar, calendario.MesActual })
        {
            await using var ambito = ambitos.CreateAsyncScope();
            await ambito.ServiceProvider.GetRequiredService<InfMenDb>().AbrirAsync(mes, usuarioId: null, calendario, cancelacion);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken cancelacion)
    {
        using var reloj = new PeriodicTimer(CadaCuanto);
        do
        {
            try
            {
                await AbrirMesesAsync(cancelacion);
            }
            catch (Exception error) when (!cancelacion.IsCancellationRequested)
            {
                registro.LogError(error, "No se pudo abrir el mes. Se intentará de nuevo en una hora.");
            }
        } while (await reloj.WaitForNextTickAsync(cancelacion));
    }
}

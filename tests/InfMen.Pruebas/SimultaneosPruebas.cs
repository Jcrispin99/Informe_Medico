using InfMen.Api.Reportes;
using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Reportes;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Pruebas;

/// <summary>Dos personas cargan el mismo reporte y guardan una después de la otra.</summary>
public sealed class SimultaneosPruebas(ApiDePrueba api) : CicloDelMes(api)
{
    private static readonly Dictionary<string, string?> SinExplicar = [];

    private sealed record Ventana(Reporte Reporte, CatalogoVigente Catalogo, Autor Autor)
    {
        public Entrega De(Medico medico) => Reporte.Entregas.Single(e => e.MedicoId == medico.Id);

        public void Guardar(Medico medico) => Reporte.Guardar(De(medico), [new ValorNuevo("1.1.1", 9, null)], Catalogo, Autor);

        public void Enviar(Medico medico) => Reporte.Enviar(De(medico), SinExplicar, Catalogo, null, Autor);
    }

    /// <returns>Si la segunda en guardar fue rechazada.</returns>
    private async Task<bool> Chocan(int reporte, int autor, Action<Ventana> primera, Action<Ventana> segunda)
    {
        var rechazada = false;
        await Api.ConBase(async una => await Api.ConBase(async otra =>
        {
            var catalogo = await una.CargarCatalogoAsync(default);
            async Task<Ventana> Cargar(DbContext db) =>
                new(await db.Set<Reporte>().Completos().SingleAsync(r => r.Id == reporte), catalogo, new Autor(autor, DateTimeOffset.UtcNow));
            var (a, b) = (await Cargar(una), await Cargar(otra));
            primera(a);
            segunda(b);

            await una.SaveChangesAsync();
            try { await otra.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { rechazada = true; }
        }));
        return rechazada;
    }

    [Fact]
    public async Task No_se_cierra_un_reporte_si_otro_devuelve_una_entrega_o_incluye_a_un_medico()
    {
        var (ana, _, reporte) = await UnaEntregaAbierta();
        await Entregar(ana);
        var nuevo = await Api.Entrar(Dominio.Usuarios.Rol.Medico);

        Assert.True(await Chocan(reporte, ana.Id, a => a.Reporte.Incluir([nuevo.Id]), b => b.Reporte.Cerrar(b.Autor)));
        await Retirar(reporte, (await Ver(reporte)).Entregas.Single(e => !e.EsTitular).Id, "No participa");
        Assert.True(await Chocan(reporte, ana.Id, a => a.Reporte.Devolver(a.De(ana), "x", a.Autor), b => b.Reporte.Cerrar(b.Autor)));
    }

    [Fact]
    public async Task No_se_guarda_un_valor_si_la_entrega_ya_se_envio_o_se_retiro()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        var (ana, luis) = (medicos[0], medicos[1]);
        await SinActividad(ana, (await MiEntrega(ana)).Id);

        Assert.True(await Chocan(reporte, ana.Id, a => a.Enviar(ana), b => b.Guardar(ana)));
        Assert.True(await Chocan(reporte, ana.Id, a => a.Reporte.Retirar(a.De(luis), "x", a.Autor), b => b.Guardar(luis)));
    }

    [Fact]
    public async Task Cambiar_de_titular_choca_con_lo_que_guardan_el_anterior_y_el_nuevo()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        var (ana, luis) = (medicos[0], medicos[1]);

        Assert.True(await Chocan(reporte, ana.Id, a => a.Reporte.CambiarTitular(luis.Id, "x", a.Catalogo, a.Autor), b => b.Guardar(ana)));
        Assert.True(await Chocan(reporte, ana.Id, a => a.Reporte.CambiarTitular(ana.Id, "x", a.Catalogo, a.Autor), b => b.Guardar(ana)));
    }

    [Fact]
    public async Task Dos_medicos_guardan_y_envian_a_la_vez_sin_chocar()
    {
        var (empresa, medicos) = await Preparar(2);
        var reporte = (await AbrirPara(empresa)).Id;
        foreach (var medico in medicos) await SinActividad(medico, (await MiEntrega(medico)).Id);

        Assert.False(await Chocan(reporte, medicos[0].Id, a => a.Guardar(medicos[0]), b => b.Guardar(medicos[1])));
        Assert.False(await Chocan(reporte, medicos[0].Id, a => a.Enviar(medicos[0]), b => b.Enviar(medicos[1])));
        Assert.Equal(18, (await Ver(reporte)).Indicadores.Single(i => i.Codigo == "1.1.1").Total);
    }
}

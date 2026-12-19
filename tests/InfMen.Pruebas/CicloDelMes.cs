using System.Net.Http.Json;
using InfMen.Api.Comun;
using InfMen.Api.Empresas;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using InfMen.Dominio.Usuarios;

namespace InfMen.Pruebas;

/// <summary>Lo que comparten las pruebas del reporte mensual: preparar una empresa, abrir, llenar y revisar.</summary>
public abstract class CicloDelMes(ApiDePrueba api) : IClassFixture<ApiDePrueba>, IAsyncLifetime
{
    protected ApiDePrueba Api => api;
    protected static readonly DateOnly Hoy = new Calendario(TimeProvider.System).Hoy;
    protected static readonly DateOnly Inicio = Hoy.AddYears(-2);
    protected static readonly Mes Pasado = Mes.De(Hoy).Anterior;
    protected HttpClient Admin { get; private set; } = null!;
    protected HttpClient Supervisor { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Admin = await Api.ClienteDe(ApiDePrueba.Admin.Correo);
        Supervisor = (await Api.Entrar(Rol.Supervisor)).Cliente;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    protected sealed record Medico(int Id, HttpClient Cliente);

    protected async Task<(int Empresa, Medico[] Medicos)> Preparar(int medicos = 1, string nombre = "Empresa")
    {
        var empresa = (await (await Admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), nombre))).Leer<EmpresaDetalle>()).Id;
        var lista = new List<Medico>();
        for (var i = 0; i < medicos; i++) lista.Add(await Contratar(empresa, Inicio));
        await (await Admin.PostAsJsonAsync($"/api/empresas/{empresa}/ordenes", new OrdenDatos("OS-1", Inicio, null, lista[0].Id))).Leer<EmpresaDetalle>();
        return (empresa, [.. lista]);
    }

    /// <param name="ordenes">Los números de las órdenes que atiende. Sin ninguno, todas.</param>
    protected async Task<Medico> Contratar(int empresa, DateOnly? desde, DateOnly? hasta = null, params string[] ordenes)
    {
        var (id, cliente) = await Api.Entrar(Rol.Medico);
        await Asignar(empresa, id, desde, hasta, ordenes);
        return new Medico(id, cliente);
    }

    protected async Task Asignar(int empresa, int medico, DateOnly? desde, DateOnly? hasta = null, params string[] ordenes)
    {
        var elegidas = (await VerEmpresa(empresa)).Ordenes.Where(o => ordenes.Contains(o.Numero)).Select(o => o.Id).ToList();
        await (await Admin.PostAsJsonAsync($"/api/empresas/{empresa}/medicos", new AsignacionDatos(medico, desde, hasta, elegidas))).Leer<EmpresaDetalle>();
    }

    protected async Task<EmpresaDetalle> VerEmpresa(int empresa) => await (await Admin.GetAsync($"/api/empresas/{empresa}")).Leer<EmpresaDetalle>();

    protected async Task Ordenar(int empresa, string numero, int? titular, DateOnly desde, DateOnly? hasta = null) =>
        await (await Admin.PostAsJsonAsync($"/api/empresas/{empresa}/ordenes", new OrdenDatos(numero, desde, hasta, titular))).Leer<EmpresaDetalle>();

    protected async Task Nombrar(int empresa, string numero, int? titular)
    {
        var orden = (await VerEmpresa(empresa)).Ordenes.Single(o => o.Numero == numero);
        await (await Admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{orden.Id}", new OrdenDatos(numero, orden.FechaContratacion, orden.FechaFin, titular))).Leer<EmpresaDetalle>();
    }

    /// <summary>Le pone fecha de fin a la orden con la que nace la empresa.</summary>
    protected async Task Terminar(int empresa, int titular, DateOnly hasta)
    {
        var orden = (await VerEmpresa(empresa)).Ordenes.Single(o => o.Numero == "OS-1").Id;
        await (await Admin.PutAsJsonAsync($"/api/empresas/{empresa}/ordenes/{orden}", new OrdenDatos("OS-1", Inicio, hasta, titular))).Leer<EmpresaDetalle>();
    }

    protected async Task<List<MovimientoDto>> Historial(int reporte) =>
        await (await Supervisor.GetAsync($"/api/reportes/{reporte}/historial")).Leer<List<MovimientoDto>>();

    protected async Task<Tablero> Abrir(Mes? mes = null) =>
        await (await Supervisor.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos((mes ?? Pasado).ToString()))).Leer<Tablero>();

    protected async Task<ReporteResumen> AbrirPara(int empresa, Mes? mes = null) => (await Abrir(mes)).Reportes.Single(r => r.Empresa.Id == empresa);

    protected async Task<ReporteDetalle> Ver(int reporte) => await (await Supervisor.GetAsync($"/api/reportes/{reporte}")).Leer<ReporteDetalle>();

    protected static async Task<EntregaDetalle> MiEntrega(Medico medico, Mes? mes = null, string? orden = null)
    {
        var mias = await (await medico.Cliente.GetAsync($"/api/entregas?mes={mes ?? Pasado}")).Leer<List<EntregaResumen>>();
        return await (await medico.Cliente.GetAsync($"/api/entregas/{mias.Single(e => orden is null || e.OrdenNumero == orden).Id}")).Leer<EntregaDetalle>();
    }

    protected static Task<HttpResponseMessage> Guardar(Medico medico, int entrega, params (string Codigo, int? Cantidad)[] valores) =>
        medico.Cliente.PutAsJsonAsync($"/api/entregas/{entrega}/valores", new ValoresDatos([.. valores.Select(v => new ValorNuevo(v.Codigo, v.Cantidad, null))]));

    protected static Task<HttpResponseMessage> Enviar(Medico medico, int entrega) => medico.Cliente.PostAsync($"/api/entregas/{entrega}/enviar", null);

    protected static Task<HttpResponseMessage> SinActividad(Medico medico, int entrega, int? seccion = null) =>
        medico.Cliente.PostAsJsonAsync($"/api/entregas/{entrega}/sin-actividad", new SinActividadDatos(seccion));

    /// <summary>Guarda esos valores, pone en 0 el resto y envía.</summary>
    protected static Task<EntregaDetalle> Entregar(Medico medico, Mes? mes = null, params (string Codigo, int? Cantidad)[] valores) =>
        EntregarDe(null, medico, mes, valores);

    protected static async Task<EntregaDetalle> EntregarDe(string? orden, Medico medico, Mes? mes = null, params (string Codigo, int? Cantidad)[] valores)
    {
        var id = (await MiEntrega(medico, mes, orden)).Id;
        await (await Guardar(medico, id, valores)).Leer<EntregaDetalle>();
        await (await SinActividad(medico, id)).Leer<EntregaDetalle>();
        return await (await Enviar(medico, id)).Leer<EntregaDetalle>();
    }

    protected async Task<(Medico Ana, int Id, int Reporte)> UnaEntregaAbierta()
    {
        var (empresa, medicos) = await Preparar();
        var reporte = await AbrirPara(empresa);
        return (medicos[0], reporte.Entregas.Single().Id, reporte.Id);
    }

    protected Task<HttpResponseMessage> Cerrar(int reporte) => Supervisor.PostAsync($"/api/reportes/{reporte}/cerrar", null);

    protected Task<HttpResponseMessage> Reabrir(int reporte, string? motivo) => Supervisor.PostAsJsonAsync($"/api/reportes/{reporte}/reabrir", new MotivoDatos(motivo));

    protected Task<HttpResponseMessage> Devolver(int reporte, int entrega, string? motivo) =>
        Supervisor.PostAsJsonAsync($"/api/reportes/{reporte}/entregas/{entrega}/devolver", new MotivoDatos(motivo));

    protected Task<HttpResponseMessage> Retirar(int reporte, int entrega, string? motivo) =>
        Supervisor.PostAsJsonAsync($"/api/reportes/{reporte}/entregas/{entrega}/retirar", new MotivoDatos(motivo));

    protected Task<HttpResponseMessage> CambiarTitular(int reporte, int medico, string? motivo) =>
        Supervisor.PutAsJsonAsync($"/api/reportes/{reporte}/titular", new TitularDatos(medico, motivo));
}

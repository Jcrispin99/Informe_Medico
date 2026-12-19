using System.Net.Http.Json;
using InfMen.Api.Comun;
using InfMen.Api.Empresas;
using InfMen.Api.Reportes;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using InfMen.Pruebas;

namespace InfMen.Demo;

/// <summary>El sistema completo con datos inventados, sin PostgreSQL. Todo se borra al cerrar.</summary>
internal static class Demo
{
    private const int Puerto = 5080;
    private const string Web = "src/InfMen.Web/dist";
    private const int MesesConHistoria = 6;

    private static readonly Mes Pasado = new Calendario(TimeProvider.System).MesPorReportar;
    private static readonly DateOnly Inicio = Pasado.Primero.AddYears(-1);

    /// <summary>Cómo queda cada empresa en el mes por reportar.</summary>
    private enum Queda { PorRevisar, Esperando, Cerrada, SinOrden }

    private static readonly (string Nombre, string Titular, string? Otro, int Trabajadores, Queda Queda)[] Empresas =
    [
        ("Minera Ejemplo S.A.C.", "ana", "luis", 208, Queda.Esperando),
        ("Transportes Costa Sur S.A.C.", "rosa", null, 96, Queda.PorRevisar),
        ("Constructora Los Pinos S.A.C.", "luis", "rosa", 154, Queda.PorRevisar),
        ("Agrícola Valle Claro S.A.C.", "rosa", null, 121, Queda.Esperando),
        ("Pesquera Bahía Azul S.A.C.", "ana", null, 183, Queda.Cerrada),
        ("Metalmecánica Los Ríos S.A.C.", "luis", null, 74, Queda.PorRevisar),
        ("Textiles del Centro S.A.C.", "rosa", null, 62, Queda.Cerrada),
        ("Servicios Lima Este S.A.C.", "ana", null, 40, Queda.SinOrden)
    ];

    /// <summary>Esta tiene además otra orden a la vez, con otros trabajadores y otro titular, que solo atiende esa.</summary>
    private static readonly (string Empresa, string Titular) OtraOrden = ("Constructora Los Pinos S.A.C.", "rosa");

    private static async Task Main()
    {
        if (!Directory.Exists(Web))
        {
            Console.WriteLine($"Primero arma las pantallas, desde la carpeta del proyecto: npm --prefix src/InfMen.Web ci && npm --prefix src/InfMen.Web run build");
            return;
        }

        Environment.SetEnvironmentVariable("ASPNETCORE_WEBROOT", Path.GetFullPath(Web));
        Environment.SetEnvironmentVariable("ASPNETCORE_TEST_CONTENTROOT_INFMEN_API", AppContext.BaseDirectory);
        Environment.SetEnvironmentVariable("Logging__LogLevel__Default", "Warning");
        var carpeta = Directory.CreateTempSubdirectory("infmen-demo-");
        try
        {
            await using var api = new ApiDePrueba { Archivo = Path.Combine(carpeta.FullName, "demo.db") };
            api.UseKestrel(Puerto);
            await api.InitializeAsync();
            await Cargar(api);
            Console.WriteLine($"""

                InfMen de demostración: http://localhost:{Puerto}
                  médica:         ana@infmen.test
                  supervisora:    carla@infmen.test
                  administrador:  admin@infmen.test
                  clave de todos: {ApiDePrueba.Clave}
                Ctrl+C para cerrar y borrar todo.
                """);
            await EsperarCierre();
        }
        finally
        {
            carpeta.Delete(recursive: true);
        }
    }

    private static Task EsperarCierre()
    {
        var cierre = new TaskCompletionSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cierre.TrySetResult(); };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => cierre.TrySetResult();
        return cierre.Task;
    }

    private static async Task Cargar(ApiDePrueba api)
    {
        var admin = await api.ClienteDe(ApiDePrueba.Admin.Correo);
        var medicos = new Dictionary<string, (int Id, HttpClient Cliente)>();
        foreach (var (clave, nombre) in new[] { ("ana", "Ana Ruiz"), ("luis", "Luis Soto"), ("rosa", "Rosa Quispe") })
            medicos[clave] = (await Crear(admin, nombre, clave, "Medico"), await api.ClienteDe($"{clave}@infmen.test"));
        await Crear(admin, "Carla Mendoza", "carla", "Supervisor");
        var carla = await api.ClienteDe("carla@infmen.test");

        foreach (var e in Empresas) await Registrar(admin, e.Nombre, medicos[e.Titular].Id, e.Otro is null ? null : medicos[e.Otro].Id, conOrden: e.Queda != Queda.SinOrden);
        var conOtraOrden = (await (await admin.GetAsync("/api/empresas")).Leer<List<EmpresaResumen>>()).Single(e => e.RazonSocial == OtraOrden.Empresa).Id;
        var (titular, rutaDeOtra) = (medicos[OtraOrden.Titular].Id, $"/api/empresas/{conOtraOrden}");
        var deOtra = await (await Exigir(admin.PostAsJsonAsync($"{rutaDeOtra}/ordenes", new OrdenDatos("OS-200", Inicio, null, titular)))).Leer<EmpresaDetalle>();
        await Exigir(admin.PutAsJsonAsync($"{rutaDeOtra}/medicos/{deOtra.Medicos.Single(m => m.Medico.Id == titular).Id}", new AsignacionDatos(titular, Inicio, null, [deOtra.Ordenes.Single(o => o.Numero == "OS-200").Id])));
        var mes = Pasado;
        for (var i = 1; i < MesesConHistoria; i++) mes = mes.Anterior;
        for (var i = 0; i < MesesConHistoria; i++, mes = Mes.De(mes.Ultimo.AddDays(1)))
        {
            await Exigir(carla.PostAsJsonAsync("/api/reportes/abrir", new AbrirDatos(mes.ToString())));
            foreach (var medico in medicos.Values) await Llenar(medico.Cliente, mes, i);
            await Revisar(carla, mes);
        }
    }

    private static async Task<int> Crear(HttpClient admin, string nombre, string correo, string rol)
    {
        var respuesta = await Exigir(admin.PostAsJsonAsync("/api/usuarios", new { nombre, correo = $"{correo}@infmen.test", rol, clave = ApiDePrueba.Clave }));
        return (await respuesta.Content.ReadFromJsonAsync<ConId>())!.Id;
    }

    private sealed record ConId(int Id);

    private static async Task Registrar(HttpClient admin, string nombre, int titular, int? otro, bool conOrden)
    {
        var empresa = await (await admin.PostAsJsonAsync("/api/empresas", new EmpresaDatos(RucPruebas.Nuevo(), nombre))).Leer<EmpresaDetalle>();
        foreach (var medico in new[] { titular, otro }.OfType<int>()) await Exigir(admin.PostAsJsonAsync($"/api/empresas/{empresa.Id}/medicos", new AsignacionDatos(medico, Inicio, null)));
        if (conOrden) await Exigir(admin.PostAsJsonAsync($"/api/empresas/{empresa.Id}/ordenes", new OrdenDatos($"OS-{100 + empresa.Id}", Inicio, null, titular)));
    }

    private static async Task Llenar(HttpClient medico, Mes mes, int vuelta)
    {
        foreach (var mia in await (await medico.GetAsync($"/api/entregas?mes={mes}")).Leer<List<EntregaResumen>>())
        {
            var empresa = Empresas.Single(e => e.Nombre == mia.Empresa.RazonSocial);
            // En el mes por reportar, a quien se espera es al titular.
            var aMedias = mes == Pasado && empresa.Queda == Queda.Esperando && mia.EsTitular;
            var ruta = $"/api/entregas/{mia.Id}";
            var cantidades = Cantidades(empresa.Trabajadores, vuelta, mia.EsTitular);
            await Exigir(medico.PutAsJsonAsync($"{ruta}/valores", new ValoresDatos(cantidades)));
            foreach (var seccion in aMedias ? [2, 3, 8] : new int?[] { null }) await Exigir(medico.PostAsJsonAsync($"{ruta}/sin-actividad", new SinActividadDatos(seccion)));
            if (aMedias) continue;

            await Exigir(medico.PostAsync($"{ruta}/enviar", null));
        }
    }

    private static List<ValorNuevo> Cantidades(int trabajadores, int vuelta, bool titular)
    {
        ValorNuevo Poner(string codigo, int cantidad, string? detalle = null) => new(codigo, cantidad, detalle);
        var porte = trabajadores / 20 + vuelta % 3;
        List<ValorNuevo> suyos =
        [
            Poner("1.1.1", porte + 2), Poner("1.1.2", porte / 3), Poner("1.1.3", vuelta % 2), Poner("1.2.1", porte + 5), Poner("1.2.2", porte / 2), Poner("1.2.3", 0),
            Poner("2.1.2", porte / 4), Poner("2.4.1", porte / 4), Poner("5.1", 1 + vuelta % 2)
        ];
        if (!titular) return suyos;

        return
        [
            .. suyos, Poner("0.1", porte / 2), Poner("0.2", trabajadores + vuelta), Poner("1.3.1", porte / 4), Poner("1.3.2", porte / 4), Poner("1.3.3", porte / 4),
            Poner("4.1", trabajadores / 4), Poner("4.2", trabajadores / 8), Poner("6.1", porte), Poner("6.6", porte / 2 + 1)
        ];
    }

    /// <summary>Cierra lo que ya pasó. Del mes por reportar, solo las que deben quedar cerradas.</summary>
    private static async Task Revisar(HttpClient carla, Mes mes)
    {
        var tablero = await (await carla.GetAsync($"/api/reportes?mes={mes}")).Leer<Tablero>();
        foreach (var reporte in tablero.Reportes.Where(r => r.Estado == EstadoReporte.EnRevision))
        {
            if (mes != Pasado || Empresas.Single(e => e.Nombre == reporte.Empresa.RazonSocial).Queda == Queda.Cerrada)
                await Exigir(carla.PostAsync($"/api/reportes/{reporte.Id}/cerrar", null));
        }
    }

    private static async Task<HttpResponseMessage> Exigir(Task<HttpResponseMessage> pedido)
    {
        var respuesta = await pedido;
        return respuesta.IsSuccessStatusCode ? respuesta : throw new InvalidOperationException($"{respuesta.RequestMessage?.RequestUri}: {await respuesta.Content.ReadAsStringAsync()}");
    }
}

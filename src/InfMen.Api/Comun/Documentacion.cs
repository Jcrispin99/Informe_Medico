using System.Text.Json;
using InfMen.Api.Empresas;
using InfMen.Api.Reportes;
using InfMen.Api.Sesion;
using InfMen.Api.Usuarios;
using InfMen.Dominio.Reportes;
using InfMen.Dominio.Usuarios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace InfMen.Api.Comun;

/// <summary>La página /scalar, para ver y probar la API a mano. Solo en desarrollo.</summary>
public static class Documentacion
{
    private const string Esquema = "Sesion";

    private const string ComoProbar = """
        **Para probar:**

        1. Abre **Sesión › Entrar con correo y clave**, pon tu correo y tu clave, y envía.
        2. Copia el valor de `token` de la respuesta.
        3. Pégalo arriba, en **Authentication › Bearer Token**. Queda guardado en este navegador y dura 8 horas.

        Los ejemplos ya vienen llenos; solo cambia los `id` por los que te salieron. Orden sugerido:

        - **Administrador:** crea un supervisor. También puede hacer todo lo que hace el supervisor.
        - **Supervisor:** crea un médico y una empresa, asígnale el médico, agrega la orden de servicio y abre el mes.
        - **Médico:** busca su entrega, guarda valores, pone 0 en lo que no tuvo y envía.
        - **Supervisor:** mira el reporte sumado, devuelve o cierra.

        Para cambiar de persona, repite los pasos 1 a 3 con su correo.
        """;

    private static readonly Dictionary<Type, object> Ejemplos = new object[]
    {
        new Credenciales("admin@ejemplo.pe", "tu-clave"),
        new CambioDeClave("tu-clave", "una-clave-nueva-larga"),
        new UsuarioNuevo("Ana Ruiz", "ana.ruiz@ejemplo.pe", Rol.Medico, "012345", "clave-inicial-larga"),
        new MedicoNuevo("Luis Soto", "luis.soto@ejemplo.pe", "067890", "clave-inicial-larga"),
        new UsuarioCambios("Ana Ruiz Soto", "ana.ruiz@ejemplo.pe", "012345", true),
        new ClaveNueva("otra-clave-inicial"),
        new EmpresaDatos("20123456786", "Minera Ejemplo S.A.C.", "Minera Ejemplo", "Av. Principal 123, Lima", "contacto@ejemplo.pe", "01 555 0000", "Rosa Díaz", true),
        new AsignacionDatos(2, new DateOnly(2026, 1, 1), null),
        new OrdenDatos("OS-2026-001", new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), 2),
        new AbrirDatos("2026-11"),
        new ValoresDatos([new ValorNuevo("1.1.1", 10, null), new ValorNuevo("0.2", 200, null), new ValorNuevo("5.10", 1, "Manejo defensivo")]),
        new SinActividadDatos(9),
        new EnviarDatos(new Dictionary<string, string?> { ["A1"] = "Se programó a trabajadores cesados el mes anterior" }),
        new MotivoDatos("Revisa la cantidad de aptos"),
        new TitularDatos(2, "El titular está de vacaciones")
    }.ToDictionary(e => e.GetType());

    public static void AddDocumentacion(this IServiceCollection servicios) => servicios.AddOpenApi(opciones =>
    {
        opciones.AddDocumentTransformer((documento, _, _) =>
        {
            documento.Info.Title = "InfMen";
            documento.Info.Description = ComoProbar;
            documento.AddComponent<IOpenApiSecurityScheme>(Esquema, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "El token que devuelve «Entrar con correo y clave»."
            });
            documento.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(Esquema, documento)] = [] }];
            return Task.CompletedTask;
        });
        opciones.AddOperationTransformer((operacion, contexto, _) =>
        {
            if (contexto.Description.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) operacion.Security = [];
            return Task.CompletedTask;
        });
        opciones.AddSchemaTransformer((esquema, contexto, _) =>
        {
            if (Ejemplos.TryGetValue(contexto.JsonTypeInfo.Type, out var ejemplo) && contexto.JsonPropertyInfo is null)
            {
                var json = contexto.ApplicationServices.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;
                esquema.Examples = [JsonSerializer.SerializeToNode(ejemplo, ejemplo.GetType(), json)!];
            }

            return Task.CompletedTask;
        });
    });

    public static void MapDocumentacion(this IEndpointRouteBuilder rutas)
    {
        rutas.MapOpenApi().AllowAnonymous();
        // Sin telemetría, asistente, fuentes externas ni botones para publicar: nada de lo que se prueba sale de la máquina.
        rutas.MapScalarApiReference(o => o
            .WithTitle("InfMen")
            .AddPreferredSecuritySchemes(Esquema)
            .EnablePersistentAuthentication()
            .HideDeveloperTools()
            .DisableTelemetry()
            .DisableAgent()
            .DisableMcp()
            .DisableDefaultFonts()).AllowAnonymous();
    }
}

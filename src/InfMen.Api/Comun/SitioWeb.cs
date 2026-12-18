using Microsoft.AspNetCore.StaticFiles;

namespace InfMen.Api.Comun;

/// <summary>Entrega las pantallas de React, que al publicar quedan en wwwroot. Se ven sin sesión; los datos, no.</summary>
public static class SitioWeb
{
    private const string CarpetaConVersion = "/assets";

    /// <summary>Solo código y datos de este mismo sitio. Los logos se muestran desde la memoria del navegador (blob).</summary>
    private const string Politica = "default-src 'self'; img-src 'self' data: blob:; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    public static void UseSitioWeb(this WebApplication app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = Preparar });
    }

    private static void Preparar(StaticFileResponseContext archivo)
    {
        var cabeceras = archivo.Context.Response.Headers;
        // El nombre de lo que está en assets cambia con su contenido; el resto se pide siempre, para ver la última versión.
        cabeceras.CacheControl = archivo.Context.Request.Path.StartsWithSegments(CarpetaConVersion) ? "public, max-age=31536000, immutable" : "no-cache";
        cabeceras.ContentSecurityPolicy = Politica;
        cabeceras.XContentTypeOptions = "nosniff";
    }
}

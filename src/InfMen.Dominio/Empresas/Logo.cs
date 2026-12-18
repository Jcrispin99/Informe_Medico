using InfMen.Dominio.Comun;

namespace InfMen.Dominio.Empresas;

public sealed class Logo
{
    public const int PesoMaximo = 1024 * 1024;

    private Logo(byte[] contenido, string tipo)
    {
        Contenido = contenido;
        Tipo = tipo;
    }

    public int EmpresaId { get; private set; }
    public byte[] Contenido { get; private set; }
    public string Tipo { get; private set; }

    internal static Logo Crear(byte[] contenido) => new(Revisado(contenido), TipoDe(contenido));

    internal void Reemplazar(byte[] contenido)
    {
        Tipo = TipoDe(contenido);
        Contenido = Revisado(contenido);
    }

    private static byte[] Revisado(byte[] contenido) =>
        contenido.Length <= PesoMaximo ? contenido : throw new ReglaIncumplidaException("El logo no puede pesar más de 1 MB.");

    // Se mira el contenido: el nombre del archivo lo elige quien lo sube.
    private static string TipoDe(byte[] contenido)
    {
        if (contenido.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "image/png";
        if (contenido.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
        throw new ReglaIncumplidaException("El logo debe ser una imagen PNG o JPG.");
    }
}

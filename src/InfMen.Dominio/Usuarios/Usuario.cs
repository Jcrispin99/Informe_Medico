using InfMen.Dominio.Comun;

namespace InfMen.Dominio.Usuarios;

public enum Rol
{
    Medico,
    Supervisor,
    Administrador
}

public sealed class Usuario
{
    public const int LargoNombre = 150;
    public const int LargoColegiatura = 20;

    public Usuario(string? nombre, Correo correo, Rol rol, string claveCifrada, string? colegiatura = null)
    {
        Rol = rol;
        Nombre = NombreValido(nombre);
        Correo = correo;
        Colegiatura = ColegiaturaValida(colegiatura);
        ClaveCifrada = claveCifrada;
    }

    public int Id { get; private set; }
    public string Nombre { get; private set; }
    public Correo Correo { get; private set; }

    /// <summary>No cambia: de él dependen las asignaciones. Si alguien cambia de función, se le crea otra cuenta.</summary>
    public Rol Rol { get; private set; }

    /// <summary>Número del colegio profesional. Solo para médicos.</summary>
    public string? Colegiatura { get; private set; }
    public string ClaveCifrada { get; private set; }
    public bool Activo { get; private set; } = true;

    public void Corregir(string? nombre, Correo correo, string? colegiatura, bool activo)
    {
        Nombre = NombreValido(nombre);
        Correo = correo;
        Colegiatura = ColegiaturaValida(colegiatura);
        Activo = activo;
    }

    public void CambiarClave(string claveCifrada) => ClaveCifrada = claveCifrada;

    private static string NombreValido(string? nombre) => Texto.Obligatorio(nombre, "el nombre", LargoNombre);

    private string? ColegiaturaValida(string? colegiatura)
    {
        var limpia = Texto.Opcional(colegiatura, "la colegiatura", LargoColegiatura);
        return limpia is null || Rol == Rol.Medico
            ? limpia
            : throw new ReglaIncumplidaException("Solo los médicos llevan número de colegiatura.");
    }
}

namespace InfMen.Dominio.Usuarios;

public enum Rol
{
    Medico,
    Supervisor,
    Administrador
}

public sealed class Usuario
{
    public Usuario(string nombre, Correo correo, Rol rol, string claveCifrada)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        Nombre = nombre.Trim();
        Correo = correo;
        Rol = rol;
        ClaveCifrada = claveCifrada;
    }

    public int Id { get; private set; }
    public string Nombre { get; private set; }
    public Correo Correo { get; private set; }
    public Rol Rol { get; private set; }
    public string ClaveCifrada { get; private set; }
    public bool Activo { get; private set; } = true;
}

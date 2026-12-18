namespace InfMen.Dominio.Comun;

/// <summary>Los datos no cumplen una regla del negocio. El mensaje se le muestra a la persona tal cual.</summary>
public class ReglaIncumplidaException(string mensaje) : Exception(mensaje);

/// <summary>Ya existe otro registro con ese dato.</summary>
public sealed class DuplicadoException(string mensaje) : ReglaIncumplidaException(mensaje);

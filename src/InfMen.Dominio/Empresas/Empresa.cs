using InfMen.Dominio.Comun;
using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Empresas;

public sealed record DatosEmpresa(
    Ruc Ruc, string? RazonSocial, string? NombreComercial, string? Direccion, Correo? Correo, string? Telefono, string? Contacto);

/// <summary>
/// Una empresa con sus órdenes y sus médicos. Todo cambio pasa por aquí,
/// así las reglas que dependen de varias partes se revisan en un solo lugar.
/// </summary>
public sealed class Empresa
{
    public const int LargoNombre = 200;
    public const int LargoDireccion = 300;
    public const int LargoTelefono = 50;

    private readonly List<OrdenServicio> _ordenes = [];
    private readonly List<Asignacion> _asignaciones = [];

    private Empresa(Ruc ruc, string razonSocial)
    {
        Ruc = ruc;
        RazonSocial = razonSocial;
    }

    public Empresa(DatosEmpresa datos) : this(datos.Ruc, "") => Corregir(datos, activa: true);

    public int Id { get; private set; }
    public Ruc Ruc { get; private set; }
    public string RazonSocial { get; private set; }
    public string? NombreComercial { get; private set; }
    public string? Direccion { get; private set; }
    public Correo? Correo { get; private set; }
    public string? Telefono { get; private set; }
    public string? Contacto { get; private set; }
    public bool Activa { get; private set; }
    public Logo? Logo { get; private set; }

    /// <summary>Cambia con cada modificación. Si dos personas guardan a la vez, la segunda se rechaza.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<OrdenServicio> Ordenes => _ordenes;
    public IReadOnlyList<Asignacion> Asignaciones => _asignaciones;

    public void Corregir(DatosEmpresa datos, bool activa)
    {
        Ruc = datos.Ruc;
        RazonSocial = Texto.Obligatorio(datos.RazonSocial, "la razón social", LargoNombre);
        NombreComercial = Texto.Opcional(datos.NombreComercial, "el nombre comercial", LargoNombre);
        Direccion = Texto.Opcional(datos.Direccion, "la dirección", LargoDireccion);
        Correo = datos.Correo;
        Telefono = Texto.Opcional(datos.Telefono, "el teléfono", LargoTelefono);
        Contacto = Texto.Opcional(datos.Contacto, "el contacto", LargoNombre);
        Activa = activa;
        Version++;
    }

    public void PonerLogo(byte[] contenido)
    {
        if (Logo is null) Logo = Logo.Crear(contenido);
        else Logo.Reemplazar(contenido);
        Version++;
    }

    /// <param name="ordenes">Las únicas órdenes que atenderá. Vacío si las atiende todas, también las que se agreguen después.</param>
    public void Asignar(Usuario? medico, Periodo periodo, IReadOnlyCollection<int> ordenes)
    {
        if (medico is not { Rol: Rol.Medico, Activo: true }) throw new ReglaIncumplidaException("Solo se puede asignar a un médico activo.");
        _asignaciones.Add(new Asignacion(medico, periodo, Elegir(ordenes)));
        Revisar();
    }

    /// <returns>Falso si la empresa no tiene esa asignación.</returns>
    public bool CambiarAsignacion(int id, Periodo periodo, IReadOnlyCollection<int> ordenes)
    {
        if (_asignaciones.Find(a => a.Id == id) is not { } asignacion) return false;
        asignacion.Cambiar(periodo, Elegir(ordenes));
        Revisar();
        return true;
    }

    /// <returns>Falso si la empresa no tiene esa asignación.</returns>
    public bool QuitarAsignacion(int id)
    {
        if (_asignaciones.RemoveAll(a => a.Id == id) == 0) return false;
        Revisar();
        return true;
    }

    private List<OrdenServicio> Elegir(IReadOnlyCollection<int> ids)
    {
        var elegidas = _ordenes.FindAll(o => ids.Contains(o.Id));
        return ids.All(id => elegidas.Exists(o => o.Id == id)) ? elegidas : throw new ReglaIncumplidaException("Una de las órdenes elegidas no es de esta empresa.");
    }

    /// <param name="titularId">Nulo si todavía no se elige: la orden se puede registrar antes que sus médicos.</param>
    public void AgregarOrden(string? numero, Periodo periodo, int? titularId)
    {
        _ordenes.Add(new OrdenServicio(numero, periodo, titularId));
        Revisar();
    }

    /// <returns>Falso si la empresa no tiene esa orden.</returns>
    public bool CambiarOrden(int id, string? numero, Periodo periodo, int? titularId)
    {
        if (_ordenes.Find(o => o.Id == id) is not { } orden) return false;
        orden.Cambiar(numero, periodo, titularId);
        Revisar();
        return true;
    }

    /// <summary>Las órdenes vigentes algún día de ese mes. Cada una tiene su propio reporte.</summary>
    public IEnumerable<OrdenServicio> OrdenesDe(Mes mes) => _ordenes.Where(o => o.Periodo.SeCruzaCon(mes.Periodo));

    /// <summary>Los médicos activos que atendieron esa orden algún día de ese mes en que estaba vigente.</summary>
    public IEnumerable<int> MedicosDe(Mes mes, OrdenServicio orden) =>
        _asignaciones.Where(a => a.Medico.Activo && a.Atiende(orden) && a.Periodo.SeCruzaCon(mes.Periodo) && a.Periodo.SeCruzaCon(orden.Periodo)).Select(a => a.MedicoId).Distinct();

    private void Revisar()
    {
        RevisarOrdenes();
        RevisarAsignaciones();
        RevisarTitulares();
        Version++;
    }

    private void RevisarOrdenes()
    {
        var repetido = _ordenes.GroupBy(o => o.Numero, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (repetido is not null) throw new DuplicadoException($"La empresa ya tiene la orden {repetido.Key}.");
    }

    private void RevisarAsignaciones()
    {
        if (_asignaciones.GroupBy(a => a.MedicoId).Any(g => Periodo.PrimerCruce(g, a => a.Periodo) is not null))
            throw new ReglaIncumplidaException("El médico ya está asignado a esta empresa en esas fechas.");
    }

    private void RevisarTitulares()
    {
        var desatendida = _ordenes.Find(o => o.TitularId is { } titular && !_asignaciones.Exists(a => a.MedicoId == titular && a.Atiende(o) && a.Periodo.LlegaAlFinDe(o.Periodo)));
        if (desatendida is not null)
            throw new ReglaIncumplidaException($"El médico titular de la orden {desatendida.Numero} debe estar asignado a ella hasta que termine.");
    }
}

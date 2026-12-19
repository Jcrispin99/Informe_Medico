using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Usuarios;

namespace InfMen.Dominio.Reportes;

public enum EstadoReporte
{
    /// <summary>Falta que algún médico envíe.</summary>
    Abierto,

    /// <summary>Todos enviaron: le toca al supervisor.</summary>
    EnRevision,
    Cerrado
}

/// <summary>El reporte de una orden de servicio en un mes. Es dueño de las entregas: todo cambio pasa por aquí y queda en el historial.</summary>
public sealed class Reporte
{
    private readonly List<Entrega> _entregas = [];
    private readonly List<Movimiento> _movimientos = [];

    private Reporte(int empresaId, int ordenId, Mes mes, string ordenNumero, int titularId)
    {
        EmpresaId = empresaId;
        OrdenId = ordenId;
        Mes = mes;
        OrdenNumero = ordenNumero;
        TitularId = titularId;
    }

    public Reporte(Empresa empresa, Mes mes, OrdenServicio orden, int titularId, Autor autor) : this(empresa.Id, orden.Id, mes, orden.Numero, titularId)
    {
        Anotar(new Movimiento(Accion.Abierto, autor));
        Incluir([titularId]);
    }

    public int Id { get; private set; }
    public int EmpresaId { get; private set; }
    public Empresa Empresa { get; private set; } = null!;
    public int OrdenId { get; private set; }
    public OrdenServicio Orden { get; private set; } = null!;
    public Mes Mes { get; private set; }

    /// <summary>El número de la orden y el titular de ese mes. No cambian aunque después cambien en la empresa.</summary>
    public string OrdenNumero { get; private set; }
    public int TitularId { get; private set; }

    public DateTimeOffset? CerradoEl { get; private set; }
    public int? CerradoPorId { get; private set; }
    public Usuario? CerradoPor { get; private set; }

    /// <summary>Cambia con cada acción del supervisor, para que dos a la vez no se contradigan.</summary>
    public int Version { get; private set; }

    public IReadOnlyList<Entrega> Entregas => _entregas;
    public IReadOnlyList<Movimiento> Movimientos => _movimientos;

    /// <summary>Se deduce de las entregas; no se guarda, para que nunca las contradiga.</summary>
    public EstadoReporte Estado =>
        CerradoEl is not null ? EstadoReporte.Cerrado
        : PorEnviar == 0 ? EstadoReporte.EnRevision
        : EstadoReporte.Abierto;

    private int PorEnviar => _entregas.Count(e => e.Estado is EstadoEntrega.Borrador or EstadoEntrega.Devuelta);

    /// <summary>Si la orden seguía vigente el último día del mes.</summary>
    public bool LlegoAlCierre => Orden.VigenteEl(Mes.Ultimo);

    /// <summary>
    /// Con cuál de los reportes del mes anterior se compara este: el de su misma orden. Si la orden es nueva,
    /// el de la única que había terminado cuando esta empezó, porque la renueva. Si terminaron varias, con ninguno.
    /// </summary>
    public Reporte? Anterior(IReadOnlyCollection<Reporte> delMesAnterior)
    {
        if (delMesAnterior.FirstOrDefault(r => r.OrdenId == OrdenId) is { } mismaOrden) return mismaOrden;
        var terminadas = delMesAnterior.Where(r => r.Orden.TerminoAlEmpezar(Orden)).ToList();
        return terminadas.Count == 1 ? terminadas[0] : null;
    }

    public bool EsTitular(Entrega entrega) => entrega.MedicoId == TitularId;

    /// <summary>Agrega una entrega a cada médico que no la tenga. Se puede repetir.</summary>
    public void Incluir(IEnumerable<int> medicos)
    {
        if (Estado == EstadoReporte.Cerrado) return;
        foreach (var medico in medicos.Except(_entregas.Select(e => e.MedicoId)).ToList())
        {
            _entregas.Add(new Entrega(medico));
            Version++;
        }
    }

    public void Guardar(Entrega entrega, IEnumerable<ValorNuevo> valores, CatalogoVigente catalogo, Autor autor)
    {
        // Mientras es el primer borrador del médico no se anota cada cambio; después de enviada una vez, sí. Lo que escribe otra persona, siempre.
        var seAnota = entrega.Estado == EstadoEntrega.Devuelta || autor.UsuarioId != entrega.MedicoId;
        foreach (var (codigo, antes, despues) in entrega.Guardar(valores, catalogo.QueLlena(EsTitular(entrega))))
        {
            if (seAnota) Anotar(new Movimiento(Accion.ValorCambiado, autor) { MedicoId = entrega.MedicoId, Codigo = codigo, Antes = antes, Despues = despues });
        }
    }

    /// <summary>Pone 0 en lo que está vacío, en una sección o en todas.</summary>
    public void SinActividad(Entrega entrega, int? seccion, CatalogoVigente catalogo, Autor autor)
    {
        var alcance = seccion is { } numero
            ? catalogo.DeSeccion(numero) ?? throw new ReglaIncumplidaException($"La sección {numero} no existe.")
            : catalogo.Indicadores;
        var vacios = entrega.Faltan(catalogo.QueLlena(EsTitular(entrega)).Intersect(alcance));
        Guardar(entrega, vacios.Select(i => new ValorNuevo(i.Codigo, 0, null)), catalogo, autor);
    }

    public void Enviar(Entrega entrega, CatalogoVigente catalogo, Autor autor)
    {
        entrega.Enviar(catalogo.QueLlena(EsTitular(entrega)), autor.Cuando);
        Anotar(new Movimiento(Accion.Enviada, autor) { MedicoId = entrega.MedicoId });
    }

    /// <summary>Devuelve una entrega para corregirla. También vuelve a incluir una que se había retirado.</summary>
    public void Devolver(Entrega entrega, string? motivo, Autor autor)
    {
        ExigirSinCerrar();
        var observacion = MotivoValido(motivo);
        entrega.Devolver(observacion);
        Decidir(new Movimiento(Accion.Devuelta, autor) { MedicoId = entrega.MedicoId, Motivo = observacion });
    }

    public void Retirar(Entrega entrega, string? motivo, Autor autor)
    {
        ExigirSinCerrar();
        if (EsTitular(entrega)) throw new ReglaIncumplidaException("Es el médico titular: primero nombra a otro para este mes.");
        var razon = MotivoValido(motivo);
        entrega.Retirar(razon);
        Decidir(new Movimiento(Accion.Retirada, autor) { MedicoId = entrega.MedicoId, Motivo = razon });
    }

    /// <summary>Cambia el titular solo en este mes. Los datos de toda la orden pasan al nuevo, que debe revisarlos.</summary>
    public void CambiarTitular(int medicoId, string? motivo, CatalogoVigente catalogo, Autor autor)
    {
        ExigirSinCerrar();
        if (medicoId == TitularId) throw new ReglaIncumplidaException("Ese médico ya es el titular de este mes.");
        var nueva = _entregas.Find(e => e.MedicoId == medicoId && e.Estado != EstadoEntrega.Retirada)
            ?? throw new ReglaIncumplidaException("El nuevo titular debe tener una entrega activa en este reporte.");
        var razon = MotivoValido(motivo);

        _entregas.Single(EsTitular).Pasar(catalogo.Indicadores.Except(catalogo.QueLlena(esTitular: false)), nueva);
        TitularId = medicoId;
        if (nueva.Estado == EstadoEntrega.Enviada) nueva.Devolver("Ahora eres el médico titular de este mes: revisa los datos de toda la orden y vuelve a enviar.");
        Decidir(new Movimiento(Accion.TitularCambiado, autor) { MedicoId = medicoId, Motivo = razon });
    }

    public void Cerrar(Autor autor)
    {
        ExigirSinCerrar();
        if (PorEnviar > 0)
            throw new ReglaIncumplidaException(PorEnviar == 1 ? "Todavía falta 1 entrega por enviar." : $"Todavía faltan {PorEnviar} entregas por enviar.");
        (CerradoEl, CerradoPorId) = (autor.Cuando, autor.UsuarioId);
        Decidir(new Movimiento(Accion.Cerrado, autor));
    }

    public void Reabrir(string? motivo, Autor autor)
    {
        if (Estado != EstadoReporte.Cerrado) throw new ReglaIncumplidaException("El reporte no está cerrado.");
        var razon = MotivoValido(motivo);
        (CerradoEl, CerradoPorId) = (null, null);
        Decidir(new Movimiento(Accion.Reabierto, autor) { Motivo = razon });
    }

    private void Anotar(Movimiento movimiento) => _movimientos.Add(movimiento);

    /// <summary>Anota una acción del supervisor. Si hay dos a la vez sobre el mismo reporte, la segunda se rechaza.</summary>
    private void Decidir(Movimiento movimiento)
    {
        Anotar(movimiento);
        Version++;
    }

    private void ExigirSinCerrar()
    {
        if (Estado == EstadoReporte.Cerrado) throw new ReglaIncumplidaException("El reporte está cerrado. Para cambiarlo, primero hay que reabrirlo.");
    }

    private static string MotivoValido(string? motivo) => Texto.Obligatorio(motivo, "el motivo", Movimiento.LargoMotivo);
}

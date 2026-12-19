using InfMen.Api.Comun;
using InfMen.Api.Datos;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Reportes;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Reportes;

/// <summary>Crea el reporte del mes de cada orden de servicio vigente que ya tiene titular, en las empresas activas. Se puede repetir: solo agrega lo que falta.</summary>
public static class AperturaDeMes
{
    private const int Intentos = 3;

    /// <param name="usuarioId">Quién lo abre. Nulo si es el sistema.</param>
    public static async Task AbrirAsync(this InfMenDb db, Mes mes, int? usuarioId, Calendario calendario, CancellationToken cancelacion)
    {
        if (mes.Primero > calendario.Hoy) throw new ReglaIncumplidaException("Ese mes todavía no empieza.");

        var autor = new Autor(usuarioId, calendario.Ahora);
        for (var intento = 1; ; intento++)
        {
            try
            {
                await CrearLoQueFaltaAsync(db, mes, autor, cancelacion);
                return;
            }
            catch (DbUpdateException) when (intento < Intentos)
            {
                // Otro lo abrió a la vez: se vuelve a mirar qué falta.
                db.ChangeTracker.Clear();
            }
        }
    }

    private static async Task CrearLoQueFaltaAsync(InfMenDb db, Mes mes, Autor autor, CancellationToken cancelacion)
    {
        var empresas = await db.Empresas.Where(e => e.Activa).Include(e => e.Ordenes).Include(e => e.Asignaciones).ThenInclude(a => a.Medico)
            .AsSplitQuery().ToListAsync(cancelacion);
        var abiertos = await db.Reportes.Where(r => r.Mes == mes).Include(r => r.Entregas).ToDictionaryAsync(r => r.OrdenId, cancelacion);

        foreach (var (empresa, orden) in empresas.SelectMany(e => e.OrdenesDe(mes), (e, o) => (e, o)))
        {
            if (!abiertos.TryGetValue(orden.Id, out var reporte))
            {
                if (orden.TitularId is not { } titularId) continue;
                db.Add(reporte = new Reporte(empresa, mes, orden, titularId, autor));
            }

            reporte.Incluir(empresa.MedicosDe(mes, orden));
        }

        await db.SaveChangesAsync(cancelacion);
    }
}

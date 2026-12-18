using InfMen.Api.Sesion;
using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Datos;

public sealed record AdminInicial(string Nombre = "", string Correo = "", string Clave = "");

/// <summary>Deja la base lista para usar. Se puede repetir: solo agrega lo que falta.</summary>
public static class CargaInicial
{
    public static async Task EjecutarAsync(InfMenDb db, CifradorDeClaves cifrador, AdminInicial admin)
    {
        await AgregarCatalogoAsync(db);
        await AgregarAdministradorAsync(db, cifrador, admin);
        await db.SaveChangesAsync();
    }

    private static async Task AgregarCatalogoAsync(InfMenDb db)
    {
        var guardadas = await db.Secciones.Include(s => s.Indicadores).ToDictionaryAsync(s => s.Numero);
        foreach (var seccion in CatalogoInicial.Secciones())
        {
            if (guardadas.TryGetValue(seccion.Numero, out var guardada)) guardada.AgregarFaltantes(seccion.Indicadores);
            else db.Add(seccion);
        }
    }

    private static async Task AgregarAdministradorAsync(InfMenDb db, CifradorDeClaves cifrador, AdminInicial admin)
    {
        if (await db.Usuarios.AnyAsync(u => u.Rol == Rol.Administrador)) return;

        var clave = cifrador.Cifrar(PoliticaDeClave.Exigir(admin.Clave));
        db.Add(new Usuario(admin.Nombre, Correo.Crear(admin.Correo), Rol.Administrador, clave));
    }
}

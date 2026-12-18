using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Datos;

public sealed class InfMenDb(DbContextOptions<InfMenDb> opciones) : DbContext(opciones)
{
    public DbSet<Seccion> Secciones => Set<Seccion>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.Entity<Seccion>(s =>
        {
            s.HasKey(x => x.Numero);
            s.Property(x => x.Numero).ValueGeneratedNever();
            s.Property(x => x.Nombre).HasMaxLength(100);
            s.Property(x => x.Fuente).HasMaxLength(300);
            s.HasMany(x => x.Indicadores).WithOne().HasForeignKey("SeccionNumero").IsRequired().OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Indicador>(i =>
        {
            i.ToTable("Indicadores");
            i.Property(x => x.Codigo).HasMaxLength(10);
            i.HasIndex(x => x.Codigo).IsUnique();
            i.Property(x => x.Subgrupo).HasMaxLength(100);
            i.Property(x => x.Nombre).HasMaxLength(200);
            i.Property(x => x.Unidad).HasMaxLength(30);
            i.Property(x => x.QueContar).HasMaxLength(300);
            i.Property(x => x.Llena).HasConversion<string>().HasMaxLength(20);
            i.Property(x => x.Anual).HasConversion<string>().HasMaxLength(20);
        });

        modelo.Entity<Usuario>(u =>
        {
            u.Property(x => x.Nombre).HasMaxLength(150);
            u.Property(x => x.Correo).HasConversion(c => c.Valor, v => Correo.Crear(v)).HasMaxLength(Correo.LargoMaximo);
            u.HasIndex(x => x.Correo).IsUnique();
            u.Property(x => x.Rol).HasConversion<string>().HasMaxLength(20);
            u.Property(x => x.ClaveCifrada).HasMaxLength(200);
        });
    }
}

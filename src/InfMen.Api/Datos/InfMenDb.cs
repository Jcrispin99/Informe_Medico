using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Datos;

public sealed class InfMenDb(DbContextOptions<InfMenDb> opciones) : DbContext(opciones)
{
    public DbSet<Seccion> Secciones => Set<Seccion>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Empresa> Empresas => Set<Empresa>();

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
            u.Property(x => x.Nombre).HasMaxLength(Usuario.LargoNombre);
            u.Property(x => x.Colegiatura).HasMaxLength(Usuario.LargoColegiatura);
            u.Property(x => x.Correo).HasConversion(c => c.Valor, v => Correo.Crear(v)).HasMaxLength(Correo.LargoMaximo);
            u.HasIndex(x => x.Correo).IsUnique();
            u.Property(x => x.Rol).HasConversion<string>().HasMaxLength(20);
            u.Property(x => x.ClaveCifrada).HasMaxLength(200);
        });

        modelo.Entity<Empresa>(e =>
        {
            e.Property(x => x.Ruc).HasConversion(r => r.Valor, v => Ruc.Crear(v)).HasMaxLength(Ruc.Largo);
            e.HasIndex(x => x.Ruc).IsUnique();
            e.Property(x => x.RazonSocial).HasMaxLength(Empresa.LargoNombre);
            e.Property(x => x.NombreComercial).HasMaxLength(Empresa.LargoNombre);
            e.Property(x => x.Direccion).HasMaxLength(Empresa.LargoDireccion);
            e.Property(x => x.Correo).HasConversion(c => c!.Valor, v => Correo.Crear(v)).HasMaxLength(Correo.LargoMaximo);
            e.Property(x => x.Telefono).HasMaxLength(Empresa.LargoTelefono);
            e.Property(x => x.Contacto).HasMaxLength(Empresa.LargoNombre);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne(x => x.Logo).WithOne().HasForeignKey<Logo>(l => l.EmpresaId);
            e.HasMany(x => x.Ordenes).WithOne().HasForeignKey(o => o.EmpresaId);
            e.HasMany(x => x.Asignaciones).WithOne().HasForeignKey(a => a.EmpresaId);
        });

        // En tabla aparte, para no traer la imagen al listar empresas.
        modelo.Entity<Logo>(l =>
        {
            l.ToTable("Logos");
            l.HasKey(x => x.EmpresaId);
            l.Property(x => x.Tipo).HasMaxLength(20);
        });

        modelo.Entity<OrdenServicio>(o =>
        {
            o.ToTable("OrdenesServicio");
            o.Property(x => x.Numero).HasMaxLength(OrdenServicio.LargoNumero);
            o.HasIndex(x => new { x.EmpresaId, x.Numero }).IsUnique();
            o.HasOne(x => x.Titular).WithMany().HasForeignKey(x => x.TitularId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Asignacion>(a =>
        {
            a.ToTable("Asignaciones");
            a.HasOne(x => x.Medico).WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

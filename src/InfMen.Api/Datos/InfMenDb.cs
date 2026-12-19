using InfMen.Dominio.Catalogo;
using InfMen.Dominio.Comun;
using InfMen.Dominio.Empresas;
using InfMen.Dominio.Reportes;
using InfMen.Dominio.Usuarios;
using Microsoft.EntityFrameworkCore;

namespace InfMen.Api.Datos;

public sealed class InfMenDb(DbContextOptions<InfMenDb> opciones) : DbContext(opciones)
{
    public DbSet<Seccion> Secciones => Set<Seccion>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Reporte> Reportes => Set<Reporte>();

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
            a.HasMany(x => x.Ordenes).WithMany().UsingEntity(
                "AsignacionOrdenes",
                o => o.HasOne(typeof(OrdenServicio)).WithMany().HasForeignKey("OrdenId").OnDelete(DeleteBehavior.Restrict),
                m => m.HasOne(typeof(Asignacion)).WithMany().HasForeignKey("AsignacionId"));
            // Siempre se cargan: si faltaran, parecería que el médico atiende todas.
            a.Navigation(x => x.Ordenes).AutoInclude();
        });

        modelo.Entity<Reporte>(r =>
        {
            r.Property(x => x.Mes).HasConversion(m => m.ToString(), t => Mes.Crear(t)).HasMaxLength(Mes.Largo);
            r.HasIndex(x => new { x.OrdenId, x.Mes }).IsUnique();
            r.HasIndex(x => x.Mes);
            r.Property(x => x.OrdenNumero).HasMaxLength(OrdenServicio.LargoNumero);
            r.Property(x => x.Version).IsConcurrencyToken();
            r.HasOne(x => x.Empresa).WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.Orden).WithMany().HasForeignKey(x => x.OrdenId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne<Usuario>().WithMany().HasForeignKey(x => x.TitularId).OnDelete(DeleteBehavior.Restrict);
            r.HasOne(x => x.CerradoPor).WithMany().HasForeignKey(x => x.CerradoPorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Entrega>(e =>
        {
            e.ToTable("Entregas");
            e.HasIndex(x => new { x.ReporteId, x.MedicoId }).IsUnique();
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Observacion).HasMaxLength(Movimiento.LargoMotivo);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne(x => x.Medico).WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<Valor>(v =>
        {
            v.ToTable("Valores");
            v.HasKey(x => new { x.EntregaId, x.IndicadorId });
            v.Property(x => x.Detalle).HasMaxLength(Valor.LargoDetalle);
            v.HasOne<Indicador>().WithMany().HasForeignKey(x => x.IndicadorId).OnDelete(DeleteBehavior.Restrict);
        });

        // Ya no se usa. Sigue aquí para no pedir una migración solo por esto: se puede quitar en la próxima que haga falta.
        modelo.Entity("Explicacion", e =>
        {
            e.ToTable("Explicaciones");
            e.Property<int>("EntregaId");
            e.Property<string>("Regla").HasMaxLength(5);
            e.Property<string>("Texto").IsRequired().HasMaxLength(500);
            e.HasKey("EntregaId", "Regla");
            e.HasOne(typeof(Entrega)).WithMany().HasForeignKey("EntregaId");
        });

        modelo.Entity<Movimiento>(m =>
        {
            m.ToTable("Movimientos");
            m.Property(x => x.Accion).HasConversion<string>().HasMaxLength(20);
            m.Property(x => x.Codigo).HasMaxLength(10);
            m.Property(x => x.Antes).HasMaxLength(Movimiento.LargoValor);
            m.Property(x => x.Despues).HasMaxLength(Movimiento.LargoValor);
            m.Property(x => x.Motivo).HasMaxLength(Movimiento.LargoMotivo);
            m.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            m.HasOne(x => x.Medico).WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

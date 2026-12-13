using Clinica.Api.Modules.AtencionClinica.Emergencias.Entity;
using Clinica.Api.Modules.AtencionClinica.Internaciones.Entity;
using Clinica.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clinica.Api.Data.Configurations.AtencionClinica;

public sealed class CamaConfiguration : AuditableEntityConfiguration<Cama>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Cama> builder)
    {
        builder.ToTable("Camas");
        builder.Property(x => x.Codigo).HasMaxLength(20).IsRequired();
        builder.Property(x => x.Ubicacion).HasMaxLength(100);
        builder.Property(x => x.Estado).IsRequired();
        builder.HasIndex(x => x.Codigo);
    }
}

public sealed class InternacionConfiguration : AuditableEntityConfiguration<Internacion>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Internacion> builder)
    {
        builder.ToTable("Internaciones");
        builder.Property(x => x.Numero).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FechaIngreso).IsRequired();
        builder.Property(x => x.MotivoIngreso).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Diagnostico).HasMaxLength(500);
        builder.Property(x => x.Estado).IsRequired();
        builder.Property(x => x.MotivoAlta).HasMaxLength(500);

        builder.HasIndex(x => x.Numero).IsUnique();
        builder.HasIndex(x => x.Estado);
        builder.HasIndex(x => x.PacienteId);
        builder.HasIndex(x => x.EmergenciaId);

        builder.HasOne(x => x.Admision).WithMany().HasForeignKey(x => x.AdmisionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Paciente).WithMany().HasForeignKey(x => x.PacienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Clinica.Api.Modules.AtencionClinica.Emergencias.Entity.Emergencia>()
            .WithMany()
            .HasForeignKey(x => x.EmergenciaId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Cama).WithMany().HasForeignKey(x => x.CamaId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class NotaEnfermeriaConfiguration : AuditableEntityConfiguration<NotaEnfermeria>
{
    protected override void ConfigureEntity(EntityTypeBuilder<NotaEnfermeria> builder)
    {
        builder.ToTable("NotasEnfermeria");
        builder.Property(x => x.FechaHora).IsRequired();
        builder.Property(x => x.Nota).HasMaxLength(1000).IsRequired();
        builder.Property(x => x.Temperatura).HasPrecision(4, 1);

        builder.HasIndex(x => x.InternacionId);

        builder.HasOne(x => x.Internacion)
            .WithMany(x => x.Notas)
            .HasForeignKey(x => x.InternacionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EmergenciaConfiguration : AuditableEntityConfiguration<Emergencia>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Emergencia> builder)
    {
        builder.ToTable("Emergencias");
        builder.Property(x => x.Numero).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FechaHoraIngreso).IsRequired();
        builder.Property(x => x.MotivoConsulta).HasMaxLength(500).IsRequired();
        builder.Property(x => x.Estado).IsRequired();
        builder.Property(x => x.Conducta).HasMaxLength(500);

        builder.HasIndex(x => x.Numero).IsUnique();
        builder.HasIndex(x => new { x.Estado, x.FechaHoraIngreso });
        builder.HasIndex(x => x.PacienteId);

        builder.HasOne(x => x.Admision).WithMany().HasForeignKey(x => x.AdmisionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Paciente).WithMany().HasForeignKey(x => x.PacienteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EmergenciaInsumoConfiguration : AuditableEntityConfiguration<EmergenciaInsumo>
{
    protected override void ConfigureEntity(EntityTypeBuilder<EmergenciaInsumo> builder)
    {
        builder.ToTable("EmergenciasInsumos");
        builder.Property(x => x.Cantidad).HasPrecision(18, 4);
        builder.Property(x => x.Observacion).HasMaxLength(300);
        builder.Property(x => x.Estado).IsRequired();

        builder.HasIndex(x => x.EmergenciaId);

        builder.HasOne(x => x.Emergencia).WithMany().HasForeignKey(x => x.EmergenciaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Almacen).WithMany().HasForeignKey(x => x.AlmacenId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Producto).WithMany().HasForeignKey(x => x.ProductoId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.PrecioUnitario).HasPrecision(18, 2);
        builder.HasOne(x => x.Dispensacion).WithMany().HasForeignKey(x => x.DispensacionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EmergenciaServicioConfiguration : AuditableEntityConfiguration<EmergenciaServicio>
{
    protected override void ConfigureEntity(EntityTypeBuilder<EmergenciaServicio> builder)
    {
        builder.ToTable("EmergenciasServicios");
        builder.Property(x => x.Cantidad).HasPrecision(18, 4);
        builder.Property(x => x.PrecioUnitario).HasPrecision(18, 2);
        builder.Property(x => x.Descuento).HasPrecision(18, 2);
        builder.Property(x => x.Total).HasPrecision(18, 2);
        builder.Property(x => x.Observacion).HasMaxLength(300);
        builder.Property(x => x.Estado).IsRequired();

        builder.HasIndex(x => x.EmergenciaId);

        builder.HasOne(x => x.Emergencia).WithMany().HasForeignKey(x => x.EmergenciaId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Servicio).WithMany().HasForeignKey(x => x.ServicioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Medico).WithMany().HasForeignKey(x => x.MedicoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.AdmisionDetalle).WithMany().HasForeignKey(x => x.AdmisionDetalleId).OnDelete(DeleteBehavior.Restrict);
    }
}

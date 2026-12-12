using Clinica.Api.Modules.Cajas.Liquidacion.Entity;
using Clinica.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clinica.Api.Data.Configurations.Cajas;

public sealed class LiquidacionConfiguration : AuditableEntityConfiguration<Liquidacion>
{
    protected override void ConfigureEntity(EntityTypeBuilder<Liquidacion> builder)
    {
        builder.ToTable("Liquidaciones");

        builder.Property(x => x.Numero).HasMaxLength(30).IsRequired();
        builder.Property(x => x.FechaHora).IsRequired();
        builder.Property(x => x.MontoArqueado).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.MontoRecibido).HasPrecision(18, 2);
        builder.Property(x => x.Diferencia).HasPrecision(18, 2);
        builder.Property(x => x.Estado).IsRequired();
        builder.Property(x => x.Observacion).HasMaxLength(500);
        builder.Property(x => x.LiquidadoPor).HasMaxLength(100);
        builder.Property(x => x.MotivoAnulacion).HasMaxLength(500);

        builder.HasIndex(x => x.Numero).IsUnique();
        builder.HasIndex(x => x.TurnoCajaId);
        builder.HasIndex(x => x.Estado);

        builder.HasOne(x => x.TurnoCaja)
            .WithMany()
            .HasForeignKey(x => x.TurnoCajaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ArqueoCaja)
            .WithMany()
            .HasForeignKey(x => x.ArqueoCajaId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

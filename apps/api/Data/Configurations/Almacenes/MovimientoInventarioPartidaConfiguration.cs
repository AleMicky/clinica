using Clinica.Api.Modules.Almacenes.MovimientoInventario.Entity;
using Clinica.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Clinica.Api.Data.Configurations.Almacenes;

public sealed class MovimientoInventarioPartidaConfiguration
    : AuditableEntityConfiguration<MovimientoInventarioPartida>
{
    protected override void ConfigureEntity(
        EntityTypeBuilder<MovimientoInventarioPartida> builder)
    {
        builder.ToTable("MovimientosInventarioPartidas");

        builder.Property(x => x.Cantidad)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.HasIndex(x => x.MovimientoInventarioDetalleId);

        builder.HasOne(x => x.MovimientoInventarioDetalle)
            .WithMany()
            .HasForeignKey(x => x.MovimientoInventarioDetalleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.PartidaInventario)
            .WithMany()
            .HasForeignKey(x => x.PartidaInventarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

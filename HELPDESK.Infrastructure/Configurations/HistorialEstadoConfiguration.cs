
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class HistorialEstadoConfiguration
    : IEntityTypeConfiguration<HistorialEstado>
{
    public void Configure(EntityTypeBuilder<HistorialEstado> builder)
    {
        builder.ToTable("HistorialEstados");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.EstadoAnterior)
            .HasConversion<int?>();

        builder.Property(h => h.EstadoNuevo)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(h => h.Motivo)
            .HasMaxLength(1000);

        builder.Property(h => h.FechaCambio)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(h => h.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(h => h.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => new { h.IncidenciaId, h.FechaCambio });
    }
}

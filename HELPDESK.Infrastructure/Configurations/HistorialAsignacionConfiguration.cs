
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class HistorialAsignacionConfiguration
    : IEntityTypeConfiguration<HistorialAsignacion>
{
    public void Configure(EntityTypeBuilder<HistorialAsignacion> builder)
    {
        builder.ToTable("HistorialAsignaciones");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.TecnicoAnteriorId);

        builder.Property(h => h.TecnicoNuevoId)
            .IsRequired();

        builder.Property(h => h.ResponsableId)
            .IsRequired();

        builder.Property(h => h.Motivo)
            .HasMaxLength(1000);

        builder.Property(h => h.FechaAsignacion)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(h => h.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(h => h.TecnicoAnteriorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(h => h.TecnicoNuevoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(h => h.ResponsableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(h => new { h.IncidenciaId, h.FechaAsignacion });
    }
}

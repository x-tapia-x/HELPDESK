
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class SolicitudAutoasignacionConfiguration
    : IEntityTypeConfiguration<SolicitudAutoasignacion>
{
    public void Configure(EntityTypeBuilder<SolicitudAutoasignacion> builder)
    {
        builder.ToTable("SolicitudesAutoasignacion");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.TecnicoId)
            .IsRequired();

        builder.Property(s => s.Estado)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(s => s.MotivoDecision)
            .HasMaxLength(1000);

        builder.Property(s => s.FechaSolicitud)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(s => s.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.TecnicoId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.ResponsableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.IncidenciaId, s.TecnicoId });
    }
}

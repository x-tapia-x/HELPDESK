
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class SolicitudConfirmacionConfiguration
    : IEntityTypeConfiguration<SolicitudConfirmacion>
{
    public void Configure(EntityTypeBuilder<SolicitudConfirmacion> builder)
    {
        builder.ToTable("SolicitudesConfirmacion");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.SolicitadaPorId)
            .IsRequired();

        builder.Property(s => s.Estado)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(s => s.FechaSolicitud)
            .IsRequired();

        builder.Property(s => s.FechaLimite)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(s => s.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(s => s.SolicitadaPorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.IncidenciaId, s.FechaSolicitud });
    }
}

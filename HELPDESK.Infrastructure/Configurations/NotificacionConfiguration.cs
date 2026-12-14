
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class NotificacionConfiguration : IEntityTypeConfiguration<Notificacion>
{
    public void Configure(EntityTypeBuilder<Notificacion> builder)
    {
        builder.ToTable("Notificaciones");

        builder.HasKey(n => n.Id);

        builder.Property(n => n.UsuarioId)
            .IsRequired();

        builder.Property(n => n.Titulo)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(n => n.Mensaje)
            .IsRequired()
            .HasMaxLength(1000);

        builder.Property(n => n.Tipo)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(n => n.FechaCreacion)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(n => n.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(n => n.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => new { n.UsuarioId, n.FechaCreacion });
    }
}

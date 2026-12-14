
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class AdjuntoConfiguration : IEntityTypeConfiguration<Adjunto>
{
    public void Configure(EntityTypeBuilder<Adjunto> builder)
    {
        builder.ToTable("Adjuntos");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.NombreArchivo)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(a => a.RutaAlmacenamiento)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(a => a.TipoContenido)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(a => a.Tamano)
            .IsRequired();

        builder.Property(a => a.FechaSubida)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(a => a.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(a => a.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(a => a.IncidenciaId);
    }
}

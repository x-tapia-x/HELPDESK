
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class ComentarioConfiguration : IEntityTypeConfiguration<Comentario>
{
    public void Configure(EntityTypeBuilder<Comentario> builder)
    {
        builder.ToTable("Comentarios");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.UsuarioId)
            .IsRequired();

        builder.Property(c => c.Tipo)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(c => c.Contenido)
            .IsRequired()
            .HasMaxLength(5000);

        builder.Property(c => c.FechaCreacion)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(c => c.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(c => c.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.IncidenciaId, c.FechaCreacion });
    }
}

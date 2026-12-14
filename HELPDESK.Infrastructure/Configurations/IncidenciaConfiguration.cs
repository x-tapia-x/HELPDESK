
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class IncidenciaConfiguration : IEntityTypeConfiguration<Incidencia>
{
    public void Configure(EntityTypeBuilder<Incidencia> builder)
    {
        builder.ToTable("Incidencias");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.Numero)
            .IsRequired()
            .HasMaxLength(20);

        builder.HasIndex(i => i.Numero)
            .IsUnique();

        builder.Property(i => i.Asunto)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(i => i.Descripcion)
            .IsRequired()
            .HasMaxLength(4000);

        builder.Property(i => i.SolicitanteId)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(i => i.SolicitanteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Categoria>()
            .WithMany()
            .HasForeignKey(i => i.CategoriaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(i => i.Estado)
            .HasConversion<int>();

        builder.Property(i => i.Prioridad)
            .HasConversion<int>();

        builder.Property(i => i.FechaCreacion)
            .IsRequired();

        builder.Property(i => i.FechaActualizacion)
            .IsRequired();
    }
}

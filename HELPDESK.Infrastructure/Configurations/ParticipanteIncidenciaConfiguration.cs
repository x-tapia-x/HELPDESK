
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class ParticipanteIncidenciaConfiguration
    : IEntityTypeConfiguration<ParticipanteIncidencia>
{
    public void Configure(EntityTypeBuilder<ParticipanteIncidencia> builder)
    {
        builder.ToTable("ParticipantesIncidencia");

        builder.HasKey(p => p.Id);

        builder.Property(p => p.UsuarioId)
            .IsRequired();

        builder.Property(p => p.Tipo)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(p => p.FechaIncorporacion)
            .IsRequired();

        builder.HasOne<Incidencia>()
            .WithMany()
            .HasForeignKey(p => p.IncidenciaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(p => p.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => new { p.IncidenciaId, p.UsuarioId });

        builder.HasIndex(p => p.IncidenciaId);
    }
}

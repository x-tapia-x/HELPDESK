
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HELPDESK.Infrastructure.Configurations;

public class RegistroAuditoriaConfiguration
    : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
    {
        builder.ToTable("RegistrosAuditoria");

        builder.HasKey(r => r.Id);

        builder.Property(r => r.UsuarioId);

        builder.Property(r => r.Accion)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(r => r.ElementoAfectado)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(r => r.IdentificadorElemento)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(r => r.Detalles)
            .HasMaxLength(2000);

        builder.Property(r => r.FechaAccion)
            .IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(r => r.UsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.FechaAccion);
    }
}

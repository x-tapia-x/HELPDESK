using System.Data;
using HELPDESK.Application.Interfaces;
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HELPDESK.Infrastructure.Services;

public class NotificacionService(ApplicationDbContext context, IIncidenciaService incidencias) : INotificacionService
{
    private async Task ExigirActivo(string id)
    {
        if (!await context.Users.AsNoTracking().AnyAsync(u => u.Id == id && u.Activo)) throw new UnauthorizedAccessException();
    }
    public async Task CrearAsync(string usuarioId, int? incidenciaId, string titulo, string mensaje, TipoNotificacion tipo)
    {
        if (string.IsNullOrWhiteSpace(titulo) || titulo.Length > 150 || string.IsNullOrWhiteSpace(mensaje) || mensaje.Length > 1000 || !Enum.IsDefined(tipo))
            throw new ArgumentException("Contenido o tipo de notificación inválido.");
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await ExigirActivo(usuarioId);
        if (incidenciaId is int id && !await incidencias.PuedeConsultarAsync(id, usuarioId)) throw new UnauthorizedAccessException();
        context.Notificaciones.Add(new Notificacion { UsuarioId = usuarioId, IncidenciaId = incidenciaId, Titulo = titulo, Mensaje = mensaje, Tipo = tipo, FechaCreacion = DateTime.UtcNow });
        await context.SaveChangesAsync();
        await tx.CommitAsync();
    }
    private async Task<IQueryable<Notificacion>> Visibles(string usuarioId)
    {
        await ExigirActivo(usuarioId);
        var accesibles = await incidencias.ObtenerIdsVisiblesAsync(usuarioId);
        return context.Notificaciones.AsNoTracking().Where(n => n.UsuarioId == usuarioId && (n.IncidenciaId == null || accesibles.Contains(n.IncidenciaId.Value)));
    }
    public async Task<List<Notificacion>> ObtenerDelUsuarioAsync(string usuarioId)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var filas = await (await Visibles(usuarioId)).OrderByDescending(n => n.FechaCreacion).ThenByDescending(n => n.Id).ToListAsync();
        await tx.CommitAsync(); return filas;
    }
    public async Task<int> ContarNoLeidasAsync(string usuarioId)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var total = await (await Visibles(usuarioId)).CountAsync(n => n.FechaLectura == null);
        await tx.CommitAsync(); return total;
    }
    public async Task MarcarComoLeidaAsync(int notificacionId, string usuarioId)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await (await Visibles(usuarioId)).AnyAsync(n => n.Id == notificacionId)) throw new UnauthorizedAccessException();
        var ahora = DateTime.UtcNow;
        await context.Notificaciones.Where(n => n.Id == notificacionId && n.UsuarioId == usuarioId && n.FechaLectura == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.FechaLectura, (DateTime?)ahora));
        await tx.CommitAsync();
    }
    public async Task MarcarTodasComoLeidasAsync(string usuarioId)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var ids = await (await Visibles(usuarioId)).Where(n => n.FechaLectura == null).Select(n => n.Id).ToListAsync();
        var ahora = DateTime.UtcNow;
        await context.Notificaciones.Where(n => n.UsuarioId == usuarioId && ids.Contains(n.Id) && n.FechaLectura == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.FechaLectura, (DateTime?)ahora));
        await tx.CommitAsync();
    }
}

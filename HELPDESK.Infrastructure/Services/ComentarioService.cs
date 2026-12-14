using System.Data;
using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;
using HELPDESK.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HELPDESK.Infrastructure.Services;

public class ComentarioService(ApplicationDbContext context, IIncidenciaService incidencias) : IComentarioService
{
    public async Task<Comentario> CrearAsync(int incidenciaId, string usuarioId, TipoComentario tipo, string contenido)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await incidencias.PuedeConsultarAsync(incidenciaId, usuarioId)) throw new UnauthorizedAccessException();
        if (tipo is not (TipoComentario.Publico or TipoComentario.Interno))
            throw new OperacionIncidenciaException("Tipo de comentario inválido.");
        if (tipo == TipoComentario.Interno && !await incidencias.PuedeVerNotasInternasAsync(incidenciaId, usuarioId))
            throw new UnauthorizedAccessException();
        if (string.IsNullOrWhiteSpace(contenido) || contenido.Trim().Length > 5000)
            throw new OperacionIncidenciaException("Escribe un comentario de entre 1 y 5000 caracteres.");
        var comentario = new Comentario { IncidenciaId = incidenciaId, UsuarioId = usuarioId,
            Tipo = tipo, Contenido = contenido.Trim(), FechaCreacion = DateTime.UtcNow };
        context.Comentarios.Add(comentario);
        if (tipo == TipoComentario.Publico)
        {
            var datos = await context.Incidencias.Where(i => i.Id == incidenciaId).Select(i => new { i.SolicitanteId, i.Numero }).SingleAsync();
            var ids = await context.ParticipantesIncidencia.Where(p => p.IncidenciaId == incidenciaId && p.FechaFin == null).Select(p => p.UsuarioId).ToListAsync();
            ids.Add(datos.SolicitanteId);
            ids.AddRange(await (from ur in context.UserRoles join r in context.Roles on ur.RoleId equals r.Id
                where r.NormalizedName == "RESPONSABLE" || r.NormalizedName == "ADMINISTRADOR" select ur.UserId).ToListAsync());
            foreach (var id in ids.Distinct().Where(x => x != usuarioId))
                if (await incidencias.PuedeConsultarAsync(incidenciaId, id))
                    context.Notificaciones.Add(new Notificacion { UsuarioId = id, IncidenciaId = incidenciaId,
                        Titulo = "Nuevo comentario público", Mensaje = $"{datos.Numero} · Hay un nuevo comentario en la incidencia.",
                        Tipo = TipoNotificacion.Informativa, FechaCreacion = comentario.FechaCreacion });
        }
        await context.SaveChangesAsync();
        await tx.CommitAsync();
        return comentario;
    }

    public async Task<List<Comentario>> ObtenerPorIncidenciaAsync(int incidenciaId, string usuarioId)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await incidencias.PuedeConsultarAsync(incidenciaId, usuarioId)) throw new UnauthorizedAccessException();
        var internas = await incidencias.PuedeVerNotasInternasAsync(incidenciaId, usuarioId);
        var resultado = await context.Comentarios.AsNoTracking().Where(c => c.IncidenciaId == incidenciaId &&
            (c.Tipo == TipoComentario.Publico || (internas && c.Tipo == TipoComentario.Interno)))
            .OrderBy(c => c.FechaCreacion).ThenBy(c => c.Id).ToListAsync();
        await tx.CommitAsync();
        return resultado;
    }
}

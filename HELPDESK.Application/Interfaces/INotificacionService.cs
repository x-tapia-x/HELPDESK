using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;

namespace HELPDESK.Application.Interfaces;

public interface INotificacionService
{
    Task CrearAsync(
        string usuarioId,
        int? incidenciaId,
        string titulo,
        string mensaje,
        TipoNotificacion tipo);

    Task<List<Notificacion>> ObtenerDelUsuarioAsync(string usuarioId);

    Task<int> ContarNoLeidasAsync(string usuarioId);
    Task MarcarComoLeidaAsync(int notificacionId, string usuarioId);
    Task MarcarTodasComoLeidasAsync(string usuarioId);
}
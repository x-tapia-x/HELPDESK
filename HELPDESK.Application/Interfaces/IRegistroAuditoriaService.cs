using HELPDESK.Application.Models;
namespace HELPDESK.Application.Interfaces;
public interface IRegistroAuditoriaService
{
    Task<bool> EsAdministradorAsync(string actor);
    Task RegistrarCambioUsuarioAsync(string actor, string usuarioId, string accion);
    Task<PaginaAuditoria> ConsultarAsync(string actor, FiltroAuditoria filtro);
    Task<AuditoriaInfo?> ObtenerAsync(string actor, int id);
}

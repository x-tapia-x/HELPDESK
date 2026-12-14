using HELPDESK.Domain.Entities;
using HELPDESK.Domain.Enums;

namespace HELPDESK.Application.Interfaces;

public interface IComentarioService
{
    Task<Comentario> CrearAsync(
        int incidenciaId,
        string usuarioId,
        TipoComentario tipo,
        string contenido);

    Task<List<Comentario>> ObtenerPorIncidenciaAsync(
        int incidenciaId,
        string usuarioId);
}
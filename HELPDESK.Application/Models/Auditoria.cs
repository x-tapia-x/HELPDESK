namespace HELPDESK.Application.Models;
public sealed record FiltroAuditoria(string? Usuario = null, string? Accion = null, string? Entidad = null, DateOnly? Desde = null, DateOnly? Hasta = null, int Pagina = 1, int TamanoPagina = 25);
public sealed record AuditoriaInfo(int Id, string? UsuarioId, string Usuario, string Accion, string Entidad, string Identificador, DateTime Fecha, string Resultado, string? Contexto);
public sealed record PaginaAuditoria(List<AuditoriaInfo> Registros, int Total, int Pagina, int TamanoPagina, FiltroAuditoria Filtro)
{
    public int TotalPaginas => Math.Max(1, (int)Math.Ceiling((double)Total / TamanoPagina));
}

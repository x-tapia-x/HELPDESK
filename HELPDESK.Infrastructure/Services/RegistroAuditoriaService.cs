using HELPDESK.Application.Exceptions;
using HELPDESK.Application.Interfaces;
using HELPDESK.Application.Models;
using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Globalization;
namespace HELPDESK.Infrastructure.Services;
public sealed class RegistroAuditoriaService(ApplicationDbContext context, TimeProvider? reloj = null, TimeZoneInfo? zona = null) : IRegistroAuditoriaService
{
    private readonly TimeProvider _reloj = reloj ?? TimeProvider.System;
    private readonly TimeZoneInfo _zona = zona ?? TimeZoneInfo.Utc;
    public Task<bool> EsAdministradorAsync(string actor) => (from u in context.Users.AsNoTracking() join ur in context.UserRoles on u.Id equals ur.UserId join r in context.Roles on ur.RoleId equals r.Id where u.Id == actor && u.Activo && r.NormalizedName == "ADMINISTRADOR" select u.Id).AnyAsync();
    private async Task ExigirAdministrador(string actor) { if (!await EsAdministradorAsync(actor)) throw new UnauthorizedAccessException(); }
    public async Task RegistrarCambioUsuarioAsync(string actor, string usuarioId, string accion)
    {
        await ExigirAdministrador(actor);
        if (accion is not ("UsuarioCreado" or "RolesInicialesAsignados" or "UsuarioActivado" or "UsuarioDesactivado")) throw new OperacionIncidenciaException("Acción de auditoría no válida.");
        if (!await context.Users.AnyAsync(u => u.Id == usuarioId)) throw new OperacionIncidenciaException("Usuario no encontrado.");
        AuditoriaEventos.Registrar(context, actor, accion, "Usuario", usuarioId, _reloj.GetUtcNow().UtcDateTime);
        await context.SaveChangesAsync();
    }
    private static string? Limpiar(string? texto, int max)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        if (texto.Length > max || texto.Any(char.IsControl)) throw new OperacionIncidenciaException("Filtro de auditoría no válido.");
        return texto.Trim();
    }
    private DateTime Limite(DateOnly fecha)
    {
        try { return TimeZoneInfo.ConvertTimeToUtc(fecha.ToDateTime(TimeOnly.MinValue), _zona); }
        catch (ArgumentException) { throw new OperacionIncidenciaException("Fecha de filtro no válida para la zona horaria."); }
    }
    public async Task<PaginaAuditoria> ConsultarAsync(string actor, FiltroAuditoria filtro)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await ExigirAdministrador(actor);
        var usuario = Limpiar(filtro.Usuario, 256); var accion = Limpiar(filtro.Accion, 150); var entidad = Limpiar(filtro.Entidad, 100);
        if (filtro.Pagina < 1 || filtro.TamanoPagina is < 1 or > 100 || filtro.Desde.HasValue && filtro.Hasta.HasValue && filtro.Desde.Value > filtro.Hasta.Value || filtro.Hasta == DateOnly.MaxValue) throw new OperacionIncidenciaException("Intervalo o paginación no válidos.");
        var query = context.RegistrosAuditoria.AsNoTracking();
        if (usuario != null) { var ids = context.Users.AsNoTracking().Where(u => u.Id == usuario || (u.Nombre + " " + u.Apellidos).Contains(usuario)).Select(u => u.Id); query = query.Where(r => r.UsuarioId == usuario || r.UsuarioId != null && ids.Contains(r.UsuarioId)); }
        if (accion != null) query = query.Where(r => r.Accion == accion);
        if (entidad != null) query = query.Where(r => r.ElementoAfectado == entidad);
        if (filtro.Desde is DateOnly desde) { var inicio = Limite(desde); query = query.Where(r => r.FechaAccion >= inicio); }
        if (filtro.Hasta is DateOnly hasta) { var fin = Limite(hasta.AddDays(1)); query = query.Where(r => r.FechaAccion < fin); }
        var total = await query.CountAsync(); var ultima = Math.Max(1, (int)Math.Ceiling((double)total / filtro.TamanoPagina)); var pagina = Math.Min(ultima, filtro.Pagina);
        var registros = await query.OrderByDescending(r => r.FechaAccion).ThenByDescending(r => r.Id).Skip((pagina - 1) * filtro.TamanoPagina).Take(filtro.TamanoPagina).ToListAsync();
        var resultado = await Proyectar(registros); await tx.CommitAsync();
        return new PaginaAuditoria(resultado, total, pagina, filtro.TamanoPagina, filtro with { Usuario = usuario, Accion = accion, Entidad = entidad, Pagina = pagina });
    }
    public async Task<AuditoriaInfo?> ObtenerAsync(string actor, int id)
    {
        await using var tx = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable); await ExigirAdministrador(actor);
        var registro = await context.RegistrosAuditoria.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id); if (registro == null) return null;
        var resultado = (await Proyectar([registro])).Single(); await tx.CommitAsync(); return resultado;
    }
    private async Task<List<AuditoriaInfo>> Proyectar(List<RegistroAuditoria> registros)
    {
        var ids = registros.Where(r => r.UsuarioId != null).Select(r => r.UsuarioId!).Distinct().ToList();
        var usuarios = ids.Count == 0 ? new Dictionary<string, string>() : await context.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nombre + " " + u.Apellidos);
        return registros.Select(r => {
            var nombre = r.UsuarioId != null && usuarios.TryGetValue(r.UsuarioId, out var n) ? n : "Autor no registrado";
            // Nunca se devuelve el texto libre histórico ni la clave interna de almacenamiento.
            string? contexto = r.ElementoAfectado == "ParticipacionIncidencia" && int.TryParse(r.Detalles, NumberStyles.None, CultureInfo.InvariantCulture, out var incidencia) && incidencia > 0 ? $"Incidencia #{incidencia}" : null;
            var resultado = r.Detalles == "ArchivoAusente" && r.Accion == "AdjuntoEliminado" ? "Metadatos eliminados; archivo ausente" : (r.Detalles == "OK" || r.Accion == "AdjuntoEliminado" && r.Detalles?.StartsWith("OK|", StringComparison.Ordinal) == true) ? "Correcto" : "Registrado";
            return new AuditoriaInfo(r.Id, r.UsuarioId, nombre, r.Accion, r.ElementoAfectado, r.IdentificadorElemento, r.FechaAccion, resultado, contexto);
        }).ToList();
    }
}

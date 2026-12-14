using HELPDESK.Domain.Entities;
using HELPDESK.Infrastructure.Data;
using System.Globalization;
namespace HELPDESK.Infrastructure.Services;
internal static class AuditoriaEventos
{
    public static void Registrar(ApplicationDbContext db, string actor, string accion, string entidad, int id, DateTime fecha, string resultado = "OK") => Registrar(db, actor, accion, entidad, id.ToString(CultureInfo.InvariantCulture), fecha, resultado);
    public static void Registrar(ApplicationDbContext db, string actor, string accion, string entidad, string id, DateTime fecha, string resultado = "OK") => db.RegistrosAuditoria.Add(new RegistroAuditoria { UsuarioId = actor, Accion = accion, ElementoAfectado = entidad, IdentificadorElemento = id, FechaAccion = fecha, Detalles = resultado });
}

using System.Globalization;

namespace HELPDESK.Web.Services;

public sealed class FechaPresentacion
{
    public FechaPresentacion(TimeZoneInfo zonaHoraria) => ZonaHoraria = zonaHoraria;

    public TimeZoneInfo ZonaHoraria { get; }

    public string Formatear(DateTime fecha, bool incluirHora = true)
    {
        // SQLite puede devolver DateTimeKind.Unspecified. Los servicios de
        // HELPDESK escriben las fechas en UTC; no asumir la zona del servidor.
        var utc = fecha.Kind switch
        {
            DateTimeKind.Utc => fecha,
            DateTimeKind.Local => fecha.ToUniversalTime(),
            _ => DateTime.SpecifyKind(fecha, DateTimeKind.Utc)
        };
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, ZonaHoraria);
        return local.ToString(incluirHora ? "dd/MM/yyyy HH:mm" : "dd/MM/yyyy",
            CultureInfo.InvariantCulture);
    }
}

using HELPDESK.Web.Services;

namespace HELPDESK.Tests;

public sealed class FechaPresentacionTests
{
    [Theory]
    [InlineData(1, "15/01/2026 13:30")]
    [InlineData(7, "15/07/2026 14:30")]
    public void Fecha_utc_y_fecha_sqlite_sin_kind_se_muestran_igual(int mes, string esperado)
    {
        var servicio = new FechaPresentacion(TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var utc = new DateTime(2026, mes, 15, 12, 30, 0, DateTimeKind.Utc);
        Assert.Equal(esperado, servicio.Formatear(utc));
        Assert.Equal(esperado, servicio.Formatear(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void Conversion_puede_cambiar_dia_y_formato_sin_hora()
    {
        var servicio = new FechaPresentacion(TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
        var utc = new DateTime(2026, 12, 31, 23, 30, 0, DateTimeKind.Utc);
        Assert.Equal("01/01/2027 00:30", servicio.Formatear(utc));
        Assert.Equal("01/01/2027", servicio.Formatear(utc, incluirHora: false));
    }
}

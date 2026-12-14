using HELPDESK.Domain.Enums;
using HELPDESK.Web.Services;
using HELPDESK.Web.ViewModels;
using System.Security.Claims;

namespace HELPDESK.Tests;

public class PresentacionIncidenciasTests
{
    private static ClaimsPrincipal Usuario(params string[] roles) => new(
        new ClaimsIdentity(roles.Select(r => new Claim(ClaimTypes.Role, r)), "Prueba"));

    [Fact]
    public void Empleado_solo_tiene_vistas_de_sus_relaciones_y_lista_autorizada()
    {
        var usuario = Usuario();
        Assert.Equal(new[] { "todas", "propias", "copia" },
            PresentacionIncidencias.Vistas(usuario).Select(v => v.Clave).ToArray());
        Assert.Equal("todas", PresentacionIncidencias.VistaActual(usuario, "asignadas"));
        Assert.Equal("todas", PresentacionIncidencias.VistaActual(usuario, "no-existe"));
    }

    [Fact]
    public void Navegacion_acumula_vistas_si_hay_varios_roles()
    {
        var usuario = Usuario("Tecnico", "Responsable");
        var vistas = PresentacionIncidencias.Vistas(usuario).Select(v => v.Clave).ToArray();
        Assert.Contains("asignadas", vistas);
        Assert.Contains("colaboraciones", vistas);
        Assert.Contains("pendientes", vistas);
        Assert.Equal("Todas las incidencias", PresentacionIncidencias.TituloGeneral(usuario));
    }

    [Fact]
    public void Los_filtros_de_presentacion_solo_reducen_las_filas_recibidas()
    {
        var filas = new List<IncidenciaListadoViewModel>
        {
            new() { Id = 1, EsSolicitante = true, Estado = EstadoIncidencia.Nueva },
            new() { Id = 2, EsCopia = true, Estado = EstadoIncidencia.Resuelta },
            new() { Id = 3, EsAsignada = true, Estado = EstadoIncidencia.EnProgreso },
            new() { Id = 4, EsColaborador = true, Estado = EstadoIncidencia.Cerrada }
        };
        Assert.Equal(1, Assert.Single(PresentacionIncidencias.Filtrar(filas, "propias")).Id);
        Assert.Equal(2, Assert.Single(PresentacionIncidencias.Filtrar(filas, "copia")).Id);
        Assert.Equal(3, Assert.Single(PresentacionIncidencias.Filtrar(filas, "asignadas")).Id);
        Assert.Equal(4, Assert.Single(PresentacionIncidencias.Filtrar(filas, "colaboraciones")).Id);
        Assert.Equal(1, Assert.Single(PresentacionIncidencias.Filtrar(filas, "pendientes")).Id);
        Assert.Equal(new[] { 1, 3 }, filas.Where(PresentacionIncidencias.Abierta).Select(i => i.Id).ToArray());
        Assert.Equal(4, PresentacionIncidencias.Filtrar(filas, "todas").Count());
    }
}

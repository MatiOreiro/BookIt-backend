using System.Net;
using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class PropuestaConsultaTests(ApiFixture api) : PropuestaTestBase(api)
{
    [Fact]
    public async Task Crear_guarda_precio_de_referencia()
    {
        var (_, propuesta) = await CrearPropuestaAsync();

        Assert.Equal(500, propuesta.Salon.PrecioReferencia);
        Assert.Equal(100, Assert.Single(propuesta.Servicios).PrecioReferencia);
        Assert.Equal(600, propuesta.TotalEstimado);
        Assert.Equal(1, propuesta.Version);
        Assert.Equal("dueño", propuesta.Rol);
        Assert.Equal("Ana", propuesta.DuenoNombre);
    }

    [Fact]
    public async Task Ver_por_id_segun_permiso()
    {
        var (dueno, propuesta) = await CrearPropuestaAsync();
        var aceptado = await AgregarColaboradorAsync(propuesta.Id, EstadoColaborador.Aceptado);
        var pendiente = await AgregarColaboradorAsync(propuesta.Id, EstadoColaborador.Pendiente);
        var rechazado = await AgregarColaboradorAsync(propuesta.Id, EstadoColaborador.Rechazado);
        var ajeno = await Api.CreateUserAsync("Otro");
        await Api.DbAsync(db => db.Propuestas.Where(p => p.Id == propuesta.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ShareToken, $"t{propuesta.Id:N}")));

        var vistaDueno = await VerAsync(dueno.Id, propuesta.Id);
        Assert.Equal("dueño", vistaDueno.Rol);
        Assert.NotNull(vistaDueno.ShareToken);
        Assert.Equal(3, vistaDueno.Colaboradores.Count);
        Assert.Equal(1, vistaDueno.SolicitudesPendientes);

        var vistaColaborador = await VerAsync(aceptado.Id, propuesta.Id);
        Assert.Equal("colaborador", vistaColaborador.Rol);
        Assert.Null(vistaColaborador.ShareToken);
        Assert.Empty(vistaColaborador.Colaboradores);
        Assert.Equal(0, vistaColaborador.SolicitudesPendientes);

        foreach (var sinPermiso in new[] { pendiente, rechazado, ajeno })
            Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(sinPermiso.Id, propuesta.Id));
        Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(null, propuesta.Id));
        Assert.Equal(HttpStatusCode.NotFound, await StatusAsync(dueno.Id, Guid.NewGuid()));
    }

    [Fact]
    public async Task Mis_propuestas_incluye_las_compartidas_aceptadas()
    {
        var (_, aceptada) = await CrearPropuestaAsync();
        var (_, pendiente) = await CrearPropuestaAsync();
        var user = await AgregarColaboradorAsync(aceptada.Id, EstadoColaborador.Aceptado);
        await Api.DbAsync(async db =>
        {
            db.PropuestaColaboradores.Add(new PropuestaColaborador { PropuestaId = pendiente.Id, UserId = user.Id });
            return await db.SaveChangesAsync();
        });

        var lista = await Api.ClientFor(user.Id).GetFromJsonAsync<List<PropuestaDto>>("/propuestas/mis-propuestas");

        var unica = Assert.Single(lista!);
        Assert.Equal(aceptada.Id, unica.Id);
        Assert.Equal("colaborador", unica.Rol);
    }

    [Fact]
    public async Task Servicio_inactivo_se_informa()
    {
        var (dueno, propuesta) = await CrearPropuestaAsync();
        var servicioId = propuesta.Servicios[0].Id;
        await Api.DbAsync(db => db.Services.Where(s => s.Id == servicioId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Activo, false)));

        var vista = await VerAsync(dueno.Id, propuesta.Id);

        Assert.False(Assert.Single(vista.Servicios).Activo);
        Assert.True(vista.Salon.Activo);
    }

    private async Task<HttpStatusCode> StatusAsync(Guid? userId, Guid propuestaId) =>
        (await Api.ClientFor(userId).GetAsync($"/propuestas/{propuestaId}")).StatusCode;
}

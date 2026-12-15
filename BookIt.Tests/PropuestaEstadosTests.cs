using System.Net;
using System.Net.Http.Json;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class PropuestaEstadosTests(ApiFixture api) : PropuestaTestBase(api)
{
    [Fact]
    public async Task Estado_de_la_propuesta()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        Assert.Equal(("Borrador", false), (p.Estado, p.FechaFija));
        Assert.Equal("SinReservar", p.Salon.Estado);

        await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada: false);
        var solicitada = await VerAsync(dueno.Id, p.Id);
        Assert.Equal(("Solicitada", true, (DateOnly?)Fecha), (solicitada.Estado, solicitada.FechaFija, solicitada.FechaEvento));
        Assert.Equal(("Solicitado", "20:00"), (solicitada.Servicios[0].Estado, solicitada.Servicios[0].Hora));

        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true);
        var confirmada = await VerAsync(dueno.Id, p.Id);
        Assert.Equal(("Confirmada", "Aceptado"), (confirmada.Estado, confirmada.Salon.Estado));
    }

    [Fact]
    public async Task Rechazo_marca_el_elemento()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: false);
        var reserva = await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada: false);

        var response = await (await ProveedorDeAsync(p.Servicios[0].Id)).DeleteAsync($"/reservas/{reserva.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var actual = await VerAsync(dueno.Id, p.Id);
        Assert.Equal(("Rechazado", "Solicitado"), (actual.Servicios[0].Estado, actual.Salon.Estado));
        Assert.Null(actual.Servicios[0].Hora);
    }

    [Fact]
    public async Task Salon_rechazado_conserva_servicio_aceptado()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var salon = await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: false);
        await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada: true);
        await (await ProveedorDeAsync(p.Salon.Id)).DeleteAsync($"/reservas/{salon.Id}");

        var actual = await VerAsync(dueno.Id, p.Id);
        Assert.Equal(("Solicitada", true, "Rechazado"), (actual.Estado, actual.FechaFija, actual.Salon.Estado));

        var otro = await Api.CreateServiceAsync("Salón", 400);
        var reemplazada = await OkAsync(Api.ClientFor(dueno.Id).PutAsJsonAsync(
            $"/propuestas/{p.Id}/items/{p.Salon.ItemId}", new { serviceId = otro.Id, version = 1 }));
        Assert.Equal((otro.Id, "SinReservar"), (reemplazada.Salon.Id, reemplazada.Salon.Estado));
        Assert.Equal("Aceptado", reemplazada.Servicios[0].Estado);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Solicitado_y_aceptado_no_se_editan(bool confirmada)
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada);
        var client = Api.ClientFor(dueno.Id);
        var otro = await Api.CreateServiceAsync();
        var url = $"/propuestas/{p.Id}/items/{p.Servicios[0].ItemId}";

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(url, new { serviceId = otro.Id, version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"{url}?version=1")).StatusCode);

        var actual = await VerAsync(dueno.Id, p.Id);
        Assert.Equal((p.Servicios[0].Id, 1), (Assert.Single(actual.Servicios).Id, actual.Version));
        Assert.Equal(1, await ContarReservasAsync(p.Servicios[0].Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rechazado_se_reemplaza_o_quita(bool reemplazar)
    {
        var (_, p) = await CrearPropuestaAsync();
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        var itemId = p.Servicios[0].ItemId;
        await Api.DbAsync(db => db.PropuestaItems.Where(i => i.Id == itemId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.FechaRechazo, DateTime.UtcNow)));
        var client = Api.ClientFor(colaborador.Id);
        Assert.Equal("Rechazado", (await VerAsync(colaborador.Id, p.Id)).Servicios[0].Estado);

        if (reemplazar)
        {
            var otro = await Api.CreateServiceAsync();
            var actual = await OkAsync(client.PutAsJsonAsync($"/propuestas/{p.Id}/items/{itemId}", new { serviceId = otro.Id, version = 1 }));
            Assert.Equal("SinReservar", actual.Servicios[0].Estado);
        }
        else
            Assert.Empty((await OkAsync(client.DeleteAsync($"/propuestas/{p.Id}/items/{itemId}?version=1"))).Servicios);
    }

    [Fact]
    public async Task Se_agregan_servicios_despues_de_reservar()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true);
        var nuevo = await Api.CreateServiceAsync();

        var actual = await OkAsync(Api.ClientFor(dueno.Id).PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = nuevo.Id, version = 1 }));

        Assert.Equal((2, "Confirmada"), (actual.Servicios.Count, actual.Estado));
    }

    [Fact]
    public async Task Total_usa_monto_acordado_y_el_link_publico_no_expone_reservas()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true, monto: 450);
        var client = Api.ClientFor(dueno.Id);

        var actual = await VerAsync(dueno.Id, p.Id);
        Assert.Equal((550m, (decimal?)450m), (actual.TotalEstimado, actual.Salon.MontoAcordado));

        await client.PostAsync($"/propuestas/{p.Id}/link", null);
        var token = (await VerAsync(dueno.Id, p.Id)).ShareToken;
        var json = await Api.ClientFor(null).GetStringAsync($"/propuestas/compartida/{token}");
        Assert.Contains("\"totalEstimado\":600", json);
        foreach (var privado in new[] { "estado", "hora", "fechaEvento", "montoAcordado", "2027" })
            Assert.DoesNotContain($"\"{privado}", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Eliminar_propuesta_con_reservas()
    {
        var (dueno, aceptada) = await CrearPropuestaAsync();
        await ReservarItemAsync(aceptada.Id, aceptada.Salon.ItemId, confirmada: true);
        await ReservarItemAsync(aceptada.Id, aceptada.Servicios[0].ItemId, confirmada: false);
        Assert.Equal(HttpStatusCode.BadRequest, (await Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{aceptada.Id}")).StatusCode);
        Assert.Equal(2, await ContarReservasAsync(aceptada.Salon.Id, aceptada.Servicios[0].Id));

        var (dueno2, pendiente) = await CrearPropuestaAsync();
        await ReservarItemAsync(pendiente.Id, pendiente.Salon.ItemId, confirmada: false);
        await Api.DbAsync(async db =>
        {
            db.Reservas.Add(new Reserva { ServiceId = pendiente.Servicios[0].Id, UserId = dueno2.Id, FechaReservaCliente = DateTime.UtcNow.AddDays(9) });
            return await db.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.NoContent, (await Api.ClientFor(dueno2.Id).DeleteAsync($"/propuestas/{pendiente.Id}")).StatusCode);
        Assert.Equal(0, await ContarReservasAsync(pendiente.Salon.Id));
        Assert.Equal(1, await ContarReservasAsync(pendiente.Servicios[0].Id));
        Assert.Equal(HttpStatusCode.NotFound, (await Api.ClientFor(dueno2.Id).GetAsync($"/propuestas/{pendiente.Id}")).StatusCode);
    }
}

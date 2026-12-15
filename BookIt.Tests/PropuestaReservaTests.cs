using System.Net;
using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class PropuestaReservaTests(ApiFixture api) : PropuestaTestBase(api)
{
    private static readonly DateTime Slot = new(2027, 3, 20, 23, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Reserva_todo_junto()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await CambiarAsync(p.Servicios[0].Id, s => s.PrecioMinimo = 130);
        p = await VerAsync(dueno.Id, p.Id);

        var actual = await OkAsync(Api.ClientFor(dueno.Id).PostAsJsonAsync($"/propuestas/{p.Id}/reservar", new
        {
            version = 1,
            fecha = "2027-03-20",
            items = new[]
            {
                new { itemId = p.Salon.ItemId, hora = "20:00", precioVisto = 500 },
                new { itemId = p.Servicios[0].ItemId, hora = "18:30", precioVisto = 130 }
            }
        }));

        Assert.Equal(("Solicitada", true, (DateOnly?)Fecha, 2), (actual.Estado, actual.FechaFija, actual.FechaEvento, actual.Version));
        Assert.Equal(("20:00", "18:30"), (actual.Salon.Hora, actual.Servicios[0].Hora));
        Assert.Equal(130, actual.Servicios[0].PrecioReferencia);
        var delProveedor = await (await ProveedorDeAsync(p.Salon.Id)).GetFromJsonAsync<List<ReservaDto>>($"/reservas/service/{p.Salon.Id}");
        var reserva = Assert.Single(delProveedor!);
        Assert.Equal((dueno.Id, false, Slot), (reserva.UserId, reserva.Confirmada, reserva.FechaReservaCliente));
    }

    [Fact]
    public async Task Si_uno_falla_no_crea_ninguna()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await OcuparAsync(p.Servicios[0].Id);

        var response = await ReservarAsync(dueno.Id, p);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(p.Servicios[0].Nombre, await response.Content.ReadAsStringAsync());
        await AssertIntactaAsync(dueno.Id, p);
    }

    [Fact]
    public async Task Precio_cambiado_no_reserva()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await CambiarAsync(p.Salon.Id, s => s.PrecioMinimo = 700);

        Assert.Equal(HttpStatusCode.Conflict, (await ReservarAsync(dueno.Id, p)).StatusCode);
        await AssertIntactaAsync(dueno.Id, p);
    }

    [Fact]
    public async Task Solo_el_dueno_reserva()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);

        Assert.Equal(HttpStatusCode.Forbidden, (await ReservarAsync(colaborador.Id, p)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ReservarAsync(null, p)).StatusCode);
        await AssertIntactaAsync(dueno.Id, p);
    }

    [Fact]
    public async Task Doble_envio()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();

            var respuestas = await Task.WhenAll(ReservarAsync(dueno.Id, p), ReservarAsync(dueno.Id, p));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
            Assert.Equal(2, await ContarReservasAsync(p.Salon.Id, p.Servicios[0].Id));
        }
    }

    [Fact]
    public async Task Compite_con_reserva_individual()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();
            var otro = await Api.CreateUserAsync("Otro");

            var propuesta = ReservarAsync(dueno.Id, p);
            var individual = Api.ClientFor(otro.Id).PostAsJsonAsync("/reservas", new { serviceId = p.Servicios[0].Id, fechaReservaCliente = Slot });
            await Task.WhenAll(propuesta, individual);

            Assert.Equal(1, await ContarReservasAsync(p.Servicios[0].Id));
            var ganoPropuesta = (await propuesta).StatusCode == HttpStatusCode.OK;
            Assert.Equal(ganoPropuesta ? HttpStatusCode.BadRequest : HttpStatusCode.Created, (await individual).StatusCode);
            Assert.Equal(ganoPropuesta ? 1 : 0, await ContarReservasAsync(p.Salon.Id));
        }
    }

    [Fact]
    public async Task Reservar_lo_agregado_despues()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true);
        await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada: true);
        var nuevo = await Api.CreateServiceAsync();
        p = await OkAsync(Api.ClientFor(dueno.Id).PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = nuevo.Id, version = 1 }));

        Assert.Equal(HttpStatusCode.BadRequest, (await ReservarAsync(dueno.Id, p, fecha: "2027-03-21")).StatusCode);
        var actual = await OkAsync(ReservarAsync(dueno.Id, p));

        Assert.Equal("Solicitado", actual.Servicios.Single(s => s.Id == nuevo.Id).Estado);
        Assert.Equal(1, await ContarReservasAsync(p.Salon.Id));
    }

    [Fact]
    public async Task Otro_salon_tras_rechazo()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        p = await OkAsync(ReservarAsync(dueno.Id, p));
        await ResponderAsync(p.Salon.Id, aceptar: false);
        await ResponderAsync(p.Servicios[0].Id, aceptar: true);
        var otro = await Api.CreateServiceAsync("Salón", 650);
        p = await OkAsync(Api.ClientFor(dueno.Id).PutAsJsonAsync($"/propuestas/{p.Id}/items/{p.Salon.ItemId}", new { serviceId = otro.Id, version = p.Version }));

        await OkAsync(ReservarAsync(dueno.Id, p));
        await ResponderAsync(otro.Id, aceptar: true);

        Assert.Equal("Confirmada", (await VerAsync(dueno.Id, p.Id)).Estado);
    }

    [Fact]
    public async Task Cancelar_solicitud()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        p = await OkAsync(ReservarAsync(dueno.Id, p));
        Assert.Equal(HttpStatusCode.Forbidden, (await CancelarAsync(colaborador.Id, p, p.Salon.ItemId)).StatusCode);
        Assert.Equal(2, await ContarReservasAsync(p.Salon.Id, p.Servicios[0].Id));

        p = await OkAsync(CancelarAsync(dueno.Id, p, p.Salon.ItemId));
        Assert.Equal(("SinReservar", 0), (p.Salon.Estado, await ContarReservasAsync(p.Salon.Id)));
        Assert.Equal(HttpStatusCode.BadRequest, (await CancelarAsync(dueno.Id, p, p.Salon.ItemId)).StatusCode);

        p = await OkAsync(CancelarAsync(dueno.Id, p, p.Servicios[0].ItemId));
        Assert.Equal(("Borrador", false), (p.Estado, p.FechaFija));
        p = await OkAsync(ReservarAsync(dueno.Id, p, fecha: "2027-03-27"));
        Assert.Equal((DateOnly?)new DateOnly(2027, 3, 27), p.FechaEvento);

        await ResponderAsync(p.Salon.Id, aceptar: true);
        Assert.Equal(HttpStatusCode.Conflict, (await CancelarAsync(dueno.Id, p, p.Salon.ItemId)).StatusCode);
        Assert.Equal(1, await ContarReservasAsync(p.Salon.Id));
    }

    [Fact]
    public async Task Cancelar_algo_ya_rechazado_pide_recargar()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        p = await OkAsync(ReservarAsync(dueno.Id, p));
        await ResponderAsync(p.Salon.Id, aceptar: false);

        var response = await CancelarAsync(dueno.Id, p, p.Salon.ItemId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("ya respondi", await response.Content.ReadAsStringAsync());
        Assert.Equal("Rechazado", (await VerAsync(dueno.Id, p.Id)).Salon.Estado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancelar_o_eliminar_mientras_rechazan(bool eliminar)
    {
        for (var intento = 0; intento < 30; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();
            p = await OkAsync(ReservarAsync(dueno.Id, p));
            var (proveedor, reservaId) = (await ProveedorDeAsync(p.Salon.Id), await ReservaDeAsync(p.Salon.Id));

            var respuestas = await Task.WhenAll(
                eliminar ? Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}") : CancelarAsync(dueno.Id, p, p.Salon.ItemId),
                proveedor.DeleteAsync($"/reservas/{reservaId}"));

            Assert.Contains(respuestas, r => r.IsSuccessStatusCode);
            foreach (var respuesta in respuestas)
                Assert.DoesNotContain("exception", await respuesta.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, await ContarReservasAsync(p.Salon.Id));
        }
    }

    [Fact]
    public async Task Eliminar_mientras_aceptan()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();
            p = await OkAsync(ReservarAsync(dueno.Id, p));
            var (proveedor, reservaId) = (await ProveedorDeAsync(p.Salon.Id), await ReservaDeAsync(p.Salon.Id));

            var respuestas = await Task.WhenAll(
                Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}"),
                proveedor.PostAsJsonAsync($"/reservas/{reservaId}/confirmar", new { horasReservadas = 4, montoAcordado = 500 }));

            Assert.Single(respuestas, r => r.IsSuccessStatusCode);
            Assert.Equal(respuestas[1].IsSuccessStatusCode ? 1 : 0, await ContarReservasAsync(p.Salon.Id));
        }
    }

    [Fact]
    public async Task Cancelar_mientras_aceptan()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();
            p = await OkAsync(ReservarAsync(dueno.Id, p));
            var (proveedor, reservaId) = (await ProveedorDeAsync(p.Salon.Id), await ReservaDeAsync(p.Salon.Id));

            var cancelar = CancelarAsync(dueno.Id, p, p.Salon.ItemId);
            var aceptar = proveedor.PostAsJsonAsync($"/reservas/{reservaId}/confirmar", new { horasReservadas = 4, montoAcordado = 500 });
            var respuestas = await Task.WhenAll(cancelar, aceptar);

            Assert.Single(respuestas, r => r.IsSuccessStatusCode);
            Assert.All(respuestas, r => Assert.True((int)r.StatusCode < 500));
            var salon = (await VerAsync(dueno.Id, p.Id)).Salon;
            Assert.Equal(respuestas[1].IsSuccessStatusCode ? "Aceptado" : "SinReservar", salon.Estado);
        }
    }

    private Task<HttpResponseMessage> ReservarAsync(Guid? userId, PropuestaDto p, string fecha = "2027-03-20") =>
        Api.ClientFor(userId).PostAsJsonAsync($"/propuestas/{p.Id}/reservar", Pedido(p, fecha: fecha));

    private Task<HttpResponseMessage> CancelarAsync(Guid userId, PropuestaDto p, Guid itemId) =>
        Api.ClientFor(userId).DeleteAsync($"/propuestas/{p.Id}/items/{itemId}/solicitud?version={p.Version}");

    private Task<Guid> ReservaDeAsync(Guid serviceId) =>
        Api.DbAsync(db => db.Reservas.Where(r => r.ServiceId == serviceId).Select(r => r.Id).SingleAsync());

    private async Task ResponderAsync(Guid serviceId, bool aceptar)
    {
        var (proveedor, id) = (await ProveedorDeAsync(serviceId), await ReservaDeAsync(serviceId));
        var response = aceptar
            ? await proveedor.PostAsJsonAsync($"/reservas/{id}/confirmar", new { horasReservadas = 4, montoAcordado = 500 })
            : await proveedor.DeleteAsync($"/reservas/{id}");
        response.EnsureSuccessStatusCode();
    }

    private async Task AssertIntactaAsync(Guid duenoId, PropuestaDto p)
    {
        var actual = await VerAsync(duenoId, p.Id);
        Assert.Equal(("Borrador", p.Version), (actual.Estado, actual.Version));
        Assert.Equal(0, await Api.DbAsync(db => db.Reservas.CountAsync(r => r.UserId == duenoId)));
    }
}

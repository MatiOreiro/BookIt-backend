using System.Net;
using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class PropuestaVerificacionTests(ApiFixture api) : PropuestaTestBase(api)
{
    [Fact]
    public async Task Todo_disponible()
    {
        var (dueno, p) = await CrearPropuestaAsync();

        var v = await VerificarAsync(dueno.Id, p);

        Assert.True(v.PuedeReservar);
        Assert.Equal((600m, (decimal?)600m), (v.TotalActual, v.TotalAnterior));
        Assert.All(v.Items, i => Assert.True(i.Disponible && i.Motivo == null && i.Alternativas.Count == 0 && i.Hora == "20:00"));
        Assert.True(v.Items[0].EsSalon);
        Assert.Equal(0, await ContarReservasAsync(p.Salon.Id, p.Servicios[0].Id));
    }

    [Fact]
    public async Task Informa_cambio_de_precio()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await CambiarAsync(p.Servicios[0].Id, s => s.PrecioMinimo = 130);

        var v = await VerificarAsync(dueno.Id, p);

        var item = v.Items.Single(i => !i.EsSalon);
        Assert.Equal(((decimal?)100m, 130m), (item.PrecioAnterior, item.PrecioActual));
        Assert.Equal(((decimal?)600m, 630m), (v.TotalAnterior, v.TotalActual));
    }

    [Fact]
    public async Task Sin_precio_guardado()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var itemId = p.Servicios[0].ItemId;
        await Api.DbAsync(db => db.PropuestaItems.Where(i => i.Id == itemId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.PrecioReferencia, (decimal?)null)));

        var v = await VerificarAsync(dueno.Id, p);

        Assert.Null(v.TotalAnterior);
        Assert.Null(v.Items.Single(i => !i.EsSalon).PrecioAnterior);
    }

    [Fact]
    public async Task No_disponible_con_alternativas()
    {
        var tipo = $"T{Guid.NewGuid():N}"[..12];
        var (dueno, p) = await CrearPropuestaAsync();
        await CambiarAsync(p.Servicios[0].Id, s => { s.Activo = false; s.TipoServicio = tipo; });
        var lejano = await Api.CreateServiceAsync(tipo, 180);
        var cercano = await Api.CreateServiceAsync(tipo.ToUpperInvariant(), 95);
        var medio = await Api.CreateServiceAsync(tipo, 120);
        await Api.CreateServiceAsync(tipo, 500);
        await Api.CreateServiceAsync(tipo, 100, activo: false);
        await Api.CreateServiceAsync("Otro", 100);
        var ocupado = await Api.CreateServiceAsync(tipo, 100);
        await OcuparAsync(ocupado.Id);
        var incluido = await Api.CreateServiceAsync(tipo, 100);
        p = await OkAsync(Api.ClientFor(dueno.Id).PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = incluido.Id, version = 1 }));

        var v = await VerificarAsync(dueno.Id, p);

        Assert.False(v.PuedeReservar);
        var item = v.Items.Single(i => i.ServiceId == p.Servicios[0].Id);
        Assert.Equal((false, "Ya no está disponible."), (item.Disponible, item.Motivo));
        Assert.Equal([cercano.Id, medio.Id, lejano.Id], item.Alternativas.Select(a => a.ServiceId));
    }

    [Fact]
    public async Task Salon_prioriza_departamento()
    {
        // El resto de los salones de la base de pruebas no cuenta: se desactivan.
        await Api.DbAsync(db => db.Services.Where(s => s.TipoServicio == "Salón" || s.TipoServicio == "Salon")
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Activo, false)));
        var (dueno, p) = await CrearPropuestaAsync();
        var mismoPrecio = await Api.CreateServiceAsync("Salón", 500);
        var mismoDepartamento = await Api.CreateServiceAsync("Salon", 900);
        await Api.DbAsync(async db =>
        {
            var barrios = await db.Barrios.ToListAsync();
            var propio = barrios[0];
            var ajeno = barrios.First(b => b.DepartamentoId != propio.DepartamentoId);
            foreach (var (id, barrio) in new[] { (p.Salon.Id, propio), (mismoDepartamento.Id, propio), (mismoPrecio.Id, ajeno) })
            {
                var direccion = new Direccion { Calle = "X", BarrioId = barrio.Id, DepartamentoId = barrio.DepartamentoId };
                db.Add(direccion);
                (await db.Services.FindAsync(id))!.DireccionCompleta = direccion;
            }
            return await db.SaveChangesAsync();
        });
        await OcuparAsync(p.Salon.Id);

        var v = await VerificarAsync(dueno.Id, p);

        Assert.Equal([mismoDepartamento.Id, mismoPrecio.Id], v.Items.Single(i => i.EsSalon).Alternativas.Select(a => a.ServiceId));
    }

    [Fact]
    public async Task Validaciones()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        async Task<HttpStatusCode> Estado(Guid userId, object body) =>
            (await Api.ClientFor(userId).PostAsJsonAsync($"/propuestas/{p.Id}/verificar", body)).StatusCode;

        Assert.Equal(HttpStatusCode.Forbidden, await Estado(colaborador.Id, Pedido(p)));
        Assert.Equal(HttpStatusCode.Conflict, await Estado(dueno.Id, Pedido(p, version: 9)));
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, new { version = 1, fecha = "2027-03-20", items = new[] { new { itemId = p.Salon.ItemId, hora = "20:00" } } }));
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, Pedido(p, extra: Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, Pedido(p, extra: p.Salon.ItemId)));
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, Pedido(p, hora: "20:10")));

        await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada: true);
        var parcial = await VerAsync(dueno.Id, p.Id);
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, Pedido(parcial, fecha: "2027-03-21")));
        Assert.Equal(HttpStatusCode.OK, await Estado(dueno.Id, Pedido(parcial)));

        var salon = await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: false);
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, Pedido(await VerAsync(dueno.Id, p.Id))));

        await (await ProveedorDeAsync(p.Salon.Id)).DeleteAsync($"/reservas/{salon.Id}");
        Assert.Equal(HttpStatusCode.BadRequest, await Estado(dueno.Id, Pedido(await VerAsync(dueno.Id, p.Id))));
    }

    private async Task<VerificacionDto> VerificarAsync(Guid userId, PropuestaDto propuesta)
    {
        var response = await Api.ClientFor(userId).PostAsJsonAsync($"/propuestas/{propuesta.Id}/verificar", Pedido(propuesta));
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<VerificacionDto>())!;
    }
}

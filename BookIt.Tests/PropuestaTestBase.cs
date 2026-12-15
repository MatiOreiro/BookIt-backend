using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

[Collection("api")]
public abstract class PropuestaTestBase(ApiFixture api)
{
    protected ApiFixture Api { get; } = api;

    /// <summary>Propuesta de un usuario nuevo, con un salón de 500 y un servicio de 100.</summary>
    protected async Task<(User Dueno, PropuestaDto Propuesta)> CrearPropuestaAsync()
    {
        var dueno = await Api.CreateUserAsync("Ana");
        var salon = await Api.CreateServiceAsync("Salón", 500);
        var servicio = await Api.CreateServiceAsync("Musica", 100);
        var response = await Api.ClientFor(dueno.Id).PostAsJsonAsync("/propuestas", new
        {
            nombre = "Cumple",
            salonId = salon.Id,
            serviceIds = new[] { servicio.Id }
        });
        response.EnsureSuccessStatusCode();
        return (dueno, (await response.Content.ReadFromJsonAsync<PropuestaDto>())!);
    }

    protected async Task<User> AgregarColaboradorAsync(Guid propuestaId, EstadoColaborador estado)
    {
        var user = await Api.CreateUserAsync("Bruno");
        await Api.DbAsync(async db =>
        {
            db.PropuestaColaboradores.Add(new PropuestaColaborador
            {
                PropuestaId = propuestaId,
                UserId = user.Id,
                Estado = estado
            });
            return await db.SaveChangesAsync();
        });
        return user;
    }

    protected async Task<PropuestaDto> VerAsync(Guid userId, Guid propuestaId) =>
        (await Api.ClientFor(userId).GetFromJsonAsync<PropuestaDto>($"/propuestas/{propuestaId}"))!;

    protected static readonly DateOnly Fecha = new(2027, 3, 20);

    /// <summary>Une el elemento a una reserva del dueño, el 20/03/2027 a las 20:00 de Uruguay.</summary>
    protected Task<Reserva> ReservarItemAsync(Guid propuestaId, Guid itemId, bool confirmada, decimal? monto = null) =>
        Api.DbAsync(async db =>
        {
            var propuesta = await db.Propuestas.Include(p => p.Items).SingleAsync(p => p.Id == propuestaId);
            var item = propuesta.Items.Single(i => i.Id == itemId);
            item.Reserva = new Reserva
            {
                ServiceId = item.ServiceId,
                UserId = propuesta.UserId,
                FechaReservaCliente = new DateTime(2027, 3, 20, 23, 0, 0, DateTimeKind.Utc),
                Confirmada = confirmada,
                MontoAcordado = monto,
                HorasReservadas = confirmada ? 4 : null
            };
            db.Reservas.Add(item.Reserva);
            propuesta.FechaEvento = Fecha;
            await db.SaveChangesAsync();
            return item.Reserva;
        });

    protected async Task<HttpClient> ProveedorDeAsync(Guid serviceId) =>
        Api.ClientFor(await Api.DbAsync(db => db.Services.Where(s => s.Id == serviceId).Select(s => s.VendorId).SingleAsync()));

    protected Task<int> ContarReservasAsync(params Guid[] serviceIds) =>
        Api.DbAsync(db => db.Reservas.CountAsync(r => serviceIds.Contains(r.ServiceId)));

    protected static async Task<PropuestaDto> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<PropuestaDto>())!;
    }

    /// <summary>Pedido con todos los elementos sin reservar, a la misma hora y con el precio que muestra la propuesta.</summary>
    protected static object Pedido(PropuestaDto p, int? version = null, string fecha = "2027-03-20", string hora = "20:00", Guid? extra = null)
    {
        var items = p.Servicios.Prepend(p.Salon).Where(i => i.Estado == "SinReservar")
            .Select(i => new { itemId = i.ItemId, hora, precioVisto = i.PrecioMinimo }).ToList();
        if (extra is { } itemId)
            items.Add(new { itemId, hora, precioVisto = 0m });
        return new { version = version ?? p.Version, fecha, items };
    }

    protected Task<int> CambiarAsync(Guid serviceId, Action<Service> change) => Api.DbAsync(async db =>
    {
        change((await db.Services.FindAsync(serviceId))!);
        return await db.SaveChangesAsync();
    });

    /// <summary>Deja el servicio ocupado el 20/03/2027 a las 20:00 de Uruguay.</summary>
    protected async Task OcuparAsync(Guid serviceId)
    {
        var otro = await Api.CreateUserAsync("Otro");
        var response = await Api.ClientFor(otro.Id).PostAsJsonAsync("/reservas",
            new { serviceId, fechaReservaCliente = new DateTime(2027, 3, 20, 23, 0, 0, DateTimeKind.Utc) });
        response.EnsureSuccessStatusCode();
    }
}

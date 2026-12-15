using System.Net;
using System.Net.Http.Json;
using BookIt.API.Infrastructure;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;

namespace BookIt.Tests;

[Collection("api")]
public class DisponibilidadTests(ApiFixture api)
{
    private static readonly DateOnly Sabado = new(2027, 3, 20);

    [Fact]
    public void Conversion_de_horario()
    {
        Assert.Equal(new DateTime(2027, 3, 20, 23, 0, 0, DateTimeKind.Utc), HorarioUruguay.ToUtcSlot(Sabado, new(20, 0)));
        var noche = HorarioUruguay.ToUtcSlot(Sabado, new(22, 30));
        Assert.Equal(new DateTime(2027, 3, 21, 1, 30, 0, DateTimeKind.Utc), noche);
        Assert.Equal(DateTimeKind.Utc, noche.Kind);
        Assert.Equal("22:30", HorarioUruguay.ToHoraLocal(noche));
        Assert.Throws<ArgumentException>(() => HorarioUruguay.ToUtcSlot(Sabado, new(20, 15)));
    }

    [Fact]
    public async Task Horario_y_dias()
    {
        var service = await CrearAsync(s => { s.DiasAtencionJson = "[6]"; s.HoraAperturaReserva = 18; s.HoraCierreReserva = 23; });

        Assert.Null(await MotivoAsync(service, Sabado, "18:00"));
        Assert.Null(await MotivoAsync(service, Sabado, "22:30"));
        Assert.Equal("Atiende de 18:00 a 23:00.", await MotivoAsync(service, Sabado, "17:30"));
        Assert.NotNull(await MotivoAsync(service, Sabado, "23:00"));
        Assert.Equal("No atiende ese día.", await MotivoAsync(service, Sabado.AddDays(1), "20:00"));
    }

    [Fact]
    public async Task Valores_por_defecto()
    {
        var service = await CrearAsync(_ => { });

        Assert.Null(await MotivoAsync(service, Sabado, "08:00"));
        Assert.Null(await MotivoAsync(service, Sabado, "21:30"));
        Assert.NotNull(await MotivoAsync(service, Sabado, "07:30"));
        Assert.NotNull(await MotivoAsync(service, Sabado, "22:00"));
        Assert.Equal("El horario ya pasó.", await MotivoAsync(service, new(2020, 1, 1), "20:00"));
        Assert.Equal("Ya no está disponible.", await MotivoAsync(await CrearAsync(s => s.Activo = false), Sabado, "20:00"));
    }

    [Fact]
    public async Task Choques()
    {
        var conVisita = await CrearAsync(_ => { });
        var conPendiente = await CrearAsync(_ => { });
        var conConfirmada = await CrearAsync(_ => { });
        var slot = HorarioUruguay.ToUtcSlot(Sabado, new(18, 0));
        await api.DbAsync(async db =>
        {
            db.Visitas.Add(new Visita { ServiceId = conVisita.Id, UserId = conVisita.VendorId, FechaHoraSolicitada = slot, Estado = "Pendiente" });
            db.Reservas.Add(new Reserva { ServiceId = conPendiente.Id, UserId = conPendiente.VendorId, FechaReservaCliente = slot });
            db.Reservas.Add(new Reserva { ServiceId = conConfirmada.Id, UserId = conConfirmada.VendorId, FechaReservaCliente = slot, Confirmada = true, HorasReservadas = 3 });
            return await db.SaveChangesAsync();
        });

        Assert.NotNull(await MotivoAsync(conVisita, Sabado, "18:00"));
        Assert.NotNull(await MotivoAsync(conPendiente, Sabado, "18:00"));
        Assert.Null(await MotivoAsync(conPendiente, Sabado, "18:30"));
        Assert.NotNull(await MotivoAsync(conConfirmada, Sabado, "18:00"));
        Assert.NotNull(await MotivoAsync(conConfirmada, Sabado, "20:30"));
        Assert.Null(await MotivoAsync(conConfirmada, Sabado, "21:00"));
    }

    [Theory]
    [InlineData("reservas", "reservas")]
    [InlineData("reservas", "visitas")]
    public async Task Pedidos_simultaneos_no_toman_el_mismo_horario(string primero, string segundo)
    {
        var user = await api.CreateUserAsync("Ana");
        for (var intento = 0; intento < 10; intento++)
        {
            var service = await CrearAsync(_ => { });
            var fecha = HorarioUruguay.ToUtcSlot(Sabado, new(18, 0));

            var respuestas = await Task.WhenAll(new[] { primero, segundo }.Select(ruta => api.ClientFor(user.Id).PostAsJsonAsync(
                $"/{ruta}", new { serviceId = service.Id, fechaReservaCliente = fecha, fechaHoraSolicitada = fecha })));

            Assert.Equal([HttpStatusCode.Created, HttpStatusCode.BadRequest], respuestas.Select(r => r.StatusCode).Order());
        }
    }

    private async Task<Service> CrearAsync(Action<Service> configure)
    {
        var service = await api.CreateServiceAsync();
        configure(service);
        await api.DbAsync(db => { db.Services.Update(service); return db.SaveChangesAsync(); });
        return service;
    }

    private Task<string?> MotivoAsync(Service service, DateOnly fecha, string hora) =>
        api.WithAsync<IDisponibilidadService, string?>(d =>
            d.GetMotivoNoDisponibleAsync(service, HorarioUruguay.ToUtcSlot(fecha, TimeOnly.Parse(hora))));
}

using System.Net;
using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class PropuestaEdicionTests(ApiFixture api) : PropuestaTestBase(api)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Dueno_y_colaborador_editan(bool comoDueno)
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        var client = Api.ClientFor(comoDueno ? dueno.Id : colaborador.Id);
        var catering = await Api.CreateServiceAsync("Catering", 300);
        var deco = await Api.CreateServiceAsync("Decoracion", 50);

        var renombrada = await OkAsync(client.PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre = "  Boda  ", version = 1 }));
        Assert.Equal(("Boda", 2), (renombrada.Nombre, renombrada.Version));

        var agregada = await OkAsync(client.PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = catering.Id, version = 2 }));
        Assert.Equal((2, 3, 900m), (agregada.Servicios.Count, agregada.Version, agregada.TotalEstimado));
        var item = agregada.Servicios.Single(s => s.Id == catering.Id);

        var reemplazada = await OkAsync(client.PutAsJsonAsync($"/propuestas/{p.Id}/items/{item.ItemId}", new { serviceId = deco.Id, version = 3 }));
        Assert.Equal(deco.Id, reemplazada.Servicios.Single(s => s.ItemId == item.ItemId).Id);
        Assert.Equal(4, reemplazada.Version);

        var quitada = await OkAsync(client.DeleteAsync($"/propuestas/{p.Id}/items/{item.ItemId}?version=4"));
        Assert.Equal((1, 5), (quitada.Servicios.Count, quitada.Version));
    }

    [Fact]
    public async Task Sin_permiso_no_edita()
    {
        var (_, p) = await CrearPropuestaAsync();
        var pendiente = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Pendiente);
        var rechazado = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Rechazado);
        var ajeno = await Api.CreateUserAsync("Otro");
        var nuevo = await Api.CreateServiceAsync();

        foreach (var (userId, esperado) in new (Guid?, HttpStatusCode)[]
        {
            (pendiente.Id, HttpStatusCode.Forbidden),
            (rechazado.Id, HttpStatusCode.Forbidden),
            (ajeno.Id, HttpStatusCode.Forbidden),
            (null, HttpStatusCode.Unauthorized)
        })
        {
            var client = Api.ClientFor(userId);
            var itemUrl = $"/propuestas/{p.Id}/items/{p.Servicios[0].ItemId}";
            Assert.Equal(esperado, (await client.PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre = "X", version = 1 })).StatusCode);
            Assert.Equal(esperado, (await client.PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = nuevo.Id, version = 1 })).StatusCode);
            Assert.Equal(esperado, (await client.PutAsJsonAsync(itemUrl, new { serviceId = nuevo.Id, version = 1 })).StatusCode);
            Assert.Equal(esperado, (await client.DeleteAsync($"{itemUrl}?version=1")).StatusCode);
        }
    }

    [Fact]
    public async Task Version_vieja_devuelve_409()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var client = Api.ClientFor(dueno.Id);
        await OkAsync(client.PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre = "Boda", version = 1 }));

        var response = await client.PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre = "Pisado", version = 1 });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Otra persona modific", await response.Content.ReadAsStringAsync());
        Assert.Equal("Boda", (await VerAsync(dueno.Id, p.Id)).Nombre);
    }

    [Fact]
    public async Task Ediciones_simultaneas_no_pisan()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();
            var (a, b) = (await Api.CreateServiceAsync(), await Api.CreateServiceAsync());

            var respuestas = await Task.WhenAll(new[] { a, b }.Select(s => Api.ClientFor(dueno.Id)
                .PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = s.Id, version = 1 })));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
            Assert.Equal(2, (await VerAsync(dueno.Id, p.Id)).Servicios.Count);
        }
    }

    [Fact]
    public async Task Agregar_el_mismo_servicio_a_la_vez_no_falla()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();
            var servicio = await Api.CreateServiceAsync();

            var respuestas = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Api.ClientFor(dueno.Id)
                .PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = servicio.Id, version = 1 })));

            Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        }
    }

    [Fact]
    public async Task Salon_se_reemplaza_pero_no_se_quita()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var client = Api.ClientFor(dueno.Id);
        var url = $"/propuestas/{p.Id}/items/{p.Salon.ItemId}";
        var otroSalon = await Api.CreateServiceAsync("Salon", 700);
        var dj = await Api.CreateServiceAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"{url}?version=1")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(url, new { serviceId = dj.Id, version = 1 })).StatusCode);
        var actual = await OkAsync(client.PutAsJsonAsync(url, new { serviceId = otroSalon.Id, version = 1 }));
        Assert.Equal((otroSalon.Id, 700m), (actual.Salon.Id, actual.Salon.PrecioReferencia));
    }

    [Fact]
    public async Task Reglas_de_servicios()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var client = Api.ClientFor(dueno.Id);
        var salon = await Api.CreateServiceAsync("Salón");
        var inactivo = await Api.CreateServiceAsync(activo: false);
        Task<HttpResponseMessage> Agregar(Guid id) =>
            client.PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = id, version = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, (await Agregar(salon.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Agregar(inactivo.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Agregar(p.Servicios[0].Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Agregar(Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(
            $"/propuestas/{p.Id}/items/{p.Servicios[0].ItemId}", new { serviceId = salon.Id, version = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/propuestas/{p.Id}/items/{Guid.NewGuid()}?version=1")).StatusCode);
        Assert.Equal(1, (await VerAsync(dueno.Id, p.Id)).Version);
    }

    [Fact]
    public async Task Puede_quedar_solo_el_salon()
    {
        var (dueno, p) = await CrearPropuestaAsync();

        var actual = await OkAsync(Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}/items/{p.Servicios[0].ItemId}?version=1"));

        Assert.Empty(actual.Servicios);
        Assert.Equal(500, actual.TotalEstimado);
    }

    [Fact]
    public async Task Reemplazar_actualiza_precio()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var caro = await Api.CreateServiceAsync(precio: 250);

        var actual = await OkAsync(Api.ClientFor(dueno.Id).PutAsJsonAsync(
            $"/propuestas/{p.Id}/items/{p.Servicios[0].ItemId}", new { serviceId = caro.Id, version = 1 }));

        Assert.Equal(250, Assert.Single(actual.Servicios).PrecioReferencia);
    }

    [Fact]
    public async Task Editar_una_propuesta_migrada_no_reordena_los_servicios()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var client = Api.ClientFor(dueno.Id);
        for (var version = 1; version <= 5; version++)
            await OkAsync(client.PostAsJsonAsync($"/propuestas/{p.Id}/items", new { serviceId = (await Api.CreateServiceAsync()).Id, version }));
        // La migración deja a todos los elementos con la fecha de la propuesta.
        await Api.DbAsync(db => db.PropuestaItems.Where(i => i.PropuestaId == p.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.FechaAgregado, p.FechaCreacion)));

        // Con fechas iguales el orden tiene que ser fijo, no el que devuelva la base.
        var antes = (await VerAsync(dueno.Id, p.Id)).Servicios.Select(s => s.ItemId).ToList();
        Assert.Equal(antes.Order(), antes);

        var nuevo = await Api.CreateServiceAsync();
        await OkAsync(client.PutAsJsonAsync($"/propuestas/{p.Id}/items/{antes[0]}", new { serviceId = nuevo.Id, version = 6 }));
        Assert.Equal(antes, (await VerAsync(dueno.Id, p.Id)).Servicios.Select(s => s.ItemId));
    }

    [Fact]
    public async Task Nombre_invalido()
    {
        var (dueno, p) = await CrearPropuestaAsync();

        foreach (var nombre in new[] { "", "   ", new string('a', 151) })
            Assert.Equal(HttpStatusCode.BadRequest, (await Api.ClientFor(dueno.Id)
                .PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre, version = 1 })).StatusCode);
    }

    private static async Task<PropuestaDto> OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<PropuestaDto>())!;
    }
}

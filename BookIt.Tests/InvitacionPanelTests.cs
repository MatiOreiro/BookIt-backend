using System.Net;
using System.Net.Http.Json;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class InvitacionPanelTests(ApiFixture api) : InvitacionTestBase(api)
{
    [Fact]
    public async Task Solo_el_dueno_accede()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        await CodigoAsync(token, Voy("Carla"));
        var respuestaId = (await VerPanelAsync(dueno.Id, p.Id)).Respuestas[0].Id;
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        var ajeno = await Api.CreateUserAsync("Otro");

        foreach (var (client, esperado) in new[]
        {
            (Api.ClientFor(colaborador.Id), HttpStatusCode.Forbidden),
            (Api.ClientFor(ajeno.Id), HttpStatusCode.Forbidden),
            (await ProveedorDeAsync(p.Salon.Id), HttpStatusCode.Forbidden),
            (Api.ClientFor(null), HttpStatusCode.Unauthorized)
        })
        {
            var url = $"/propuestas/{p.Id}/invitacion";
            Assert.Equal(esperado, (await client.GetAsync(url)).StatusCode);
            Assert.Equal(esperado, (await client.PostAsync($"{url}?renovar=true", null)).StatusCode);
            Assert.Equal(esperado, (await client.PutAsJsonAsync(url, new { abierta = false })).StatusCode);
            Assert.Equal(esperado, (await client.DeleteAsync($"{url}/respuestas/{respuestaId}")).StatusCode);
        }

        var panel = await VerPanelAsync(dueno.Id, p.Id);
        Assert.Equal((token, "Abierta", 1), (panel.Token, panel.Estado, panel.Respuestas.Count));
    }

    [Fact]
    public async Task Solo_con_propuesta_confirmada()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var client = Api.ClientFor(dueno.Id);
        var url = $"/propuestas/{p.Id}/invitacion";

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, null)).StatusCode);
        Assert.Equal("NoDisponible", (await VerPanelAsync(dueno.Id, p.Id)).Estado);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(url, new { abierta = true })).StatusCode);
        await ReservarItemAsync(p.Id, p.Servicios[0].ItemId, confirmada: true);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(url, null)).StatusCode);

        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true);
        var sinCrear = await VerPanelAsync(dueno.Id, p.Id);
        Assert.Equal(("SinCrear", (string?)null), (sinCrear.Estado, sinCrear.Token));
        Assert.False((await VerAsync(dueno.Id, p.Id)).TieneInvitacion);
        Assert.NotNull((await PanelAsync(client.PostAsync(url, null))).Token);
        Assert.True((await VerAsync(dueno.Id, p.Id)).TieneInvitacion);
    }

    [Fact]
    public async Task Crear_es_estable_y_renovar_cambia_el_codigo()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true);
        var url = $"/propuestas/{p.Id}/invitacion";

        var paneles = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => PanelAsync(Api.ClientFor(dueno.Id).PostAsync(url, null))));
        var token = Assert.Single(paneles.Select(x => x.Token).Distinct())!;
        Assert.True(token.Length >= 22);
        Assert.Equal(HttpStatusCode.OK, (await Api.ClientFor(null).GetAsync($"/invitaciones/{token}")).StatusCode);

        var renovado = (await PanelAsync(Api.ClientFor(dueno.Id).PostAsync($"{url}?renovar=true", null))).Token;
        Assert.NotEqual(token, renovado);
        Assert.Equal(renovado, (await PanelAsync(Api.ClientFor(dueno.Id).PostAsync(url, null))).Token);
    }

    [Fact]
    public async Task Panel_resume_respuestas()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        await CambiarAsync(p.Salon.Id, s => s.Capacidad = 100);
        var carla = Voy("Carla", "Leo");
        carla.Personas[0].Vegetariano = true;
        carla.Personas[1].NoAlcohol = true;
        carla.Personas[1].Otra = " Maní ";
        await CodigoAsync(token, carla);
        await CodigoAsync(token, Voy("Martín"));
        await CodigoAsync(token, NoVoy("Sofía"));

        var panel = await VerPanelAsync(dueno.Id, p.Id);

        Assert.Equal((2, 1, 3, (int?)100), (panel.Aceptaron, panel.NoVan, panel.Personas, panel.Capacidad));
        Assert.Equal([("ninguna", 1), ("vegetariano", 1), ("varias", 1)], panel.Grupos.Select(g => (g.Clave, g.Cantidad)));
        Assert.Equal(1, panel.Totales.Single(t => t.Clave == "otra").Cantidad);
        Assert.Equal(("Cumple", (DateOnly?)Fecha, "20:00"), (panel.Nombre, panel.Fecha, panel.Hora));
        var respuesta = panel.Respuestas.Single(r => r.Personas[0].Nombre == "Carla");
        Assert.Equal(("Leo", "Maní"), (respuesta.Personas[1].Nombre, respuesta.Personas[1].Otra));
    }

    [Fact]
    public async Task En_pausa_se_sabe_si_esta_abierta()
    {
        var (dueno, p, _) = await CrearInvitacionAsync();
        await Api.DbAsync(db => db.Reservas.Where(r => r.ServiceId == p.Salon.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Confirmada, false)));

        foreach (var abierta in new[] { false, true })
        {
            var panel = await PanelAsync(Api.ClientFor(dueno.Id).PutAsJsonAsync($"/propuestas/{p.Id}/invitacion", new { abierta }));
            Assert.Equal(("Pausada", abierta), (panel.Estado, panel.Abierta));
        }
    }

    [Fact]
    public async Task Marca_nombres_repetidos()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        await CodigoAsync(token, Voy("Leo Díaz"));
        await CodigoAsync(token, Voy("Ana", " leo díaz "));
        await CodigoAsync(token, Voy("Sofía"));

        var panel = await VerPanelAsync(dueno.Id, p.Id);

        Assert.Equal(["Ana", "Leo Díaz"], panel.Respuestas.Where(r => r.NombreRepetido).Select(r => r.Personas[0].Nombre).Order());
    }

    [Fact]
    public async Task Quitar_respuesta()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var (otroDueno, otra, _) = await CrearInvitacionAsync();
        await CodigoAsync(token, Voy("Carla", "Leo"));
        var id = (await VerPanelAsync(dueno.Id, p.Id)).Respuestas[0].Id;

        Assert.Equal(HttpStatusCode.NotFound, (await Api.ClientFor(otroDueno.Id).DeleteAsync($"/propuestas/{otra.Id}/invitacion/respuestas/{id}")).StatusCode);
        var url = $"/propuestas/{p.Id}/invitacion/respuestas/{id}";
        Assert.Equal(HttpStatusCode.NoContent, (await Api.ClientFor(dueno.Id).DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Api.ClientFor(dueno.Id).DeleteAsync(url)).StatusCode);
        Assert.Equal(0, (await VerPanelAsync(dueno.Id, p.Id)).Personas);
    }

    [Fact]
    public async Task Panel_no_expone_codigos_y_la_propuesta_tampoco()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var codigo = await CodigoAsync(token, Voy("Carla"));
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);

        Assert.DoesNotContain(codigo, await Api.ClientFor(dueno.Id).GetStringAsync($"/propuestas/{p.Id}/invitacion"));
        Assert.DoesNotContain(token, await Api.ClientFor(colaborador.Id).GetStringAsync($"/propuestas/{p.Id}"));
    }

    [Fact]
    public async Task Eliminar_la_propuesta_elimina_la_lista()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var codigo = await CodigoAsync(token, Voy("Carla"));
        var reservaId = await Api.DbAsync(db => db.Reservas.Where(r => r.ServiceId == p.Salon.Id).Select(r => r.Id).SingleAsync());
        await (await ProveedorDeAsync(p.Salon.Id)).DeleteAsync($"/reservas/{reservaId}");

        Assert.Equal(HttpStatusCode.NoContent, (await Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Api.ClientFor(null).GetAsync($"/invitaciones/respuestas/{codigo}")).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class InvitacionPublicaTests(ApiFixture api) : InvitacionTestBase(api)
{
    [Fact]
    public async Task Invitacion_publica_no_expone_datos_privados()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        await CodigoAsync(token, Voy("Carla Secreta"));

        var json = await Api.ClientFor(null).GetStringAsync($"/invitaciones/{token}");

        foreach (var privado in new[] { dueno.Email, dueno.Telefono, dueno.Id.ToString(), p.Id.ToString(), p.Salon.Id.ToString(), "48765", p.Servicios[0].Nombre, "Secreta" })
            Assert.DoesNotContain(privado, json);
        var invitacion = (await Api.ClientFor(null).GetFromJsonAsync<InvitacionPublicaDto>($"/invitaciones/{token}"))!;
        Assert.Equal(("Cumple", "Ana", (DateOnly?)Fecha, "20:00"), (invitacion.Nombre, invitacion.Organizador, invitacion.Fecha, invitacion.Hora));
        Assert.Equal((p.Salon.Nombre, "Montevideo", "Abierta", (string?)null), (invitacion.Salon, invitacion.Direccion, invitacion.Estado, invitacion.Mensaje));
    }

    [Fact]
    public async Task Responder_y_cambiar()
    {
        var (_, _, token) = await CrearInvitacionAsync();
        var dto = Voy("  Carla  ", "Leo", "Sol");
        dto.Personas[0].Celiaco = true;
        var codigo = await CodigoAsync(token, dto);

        var leida = await MiRespuestaAsync(codigo);
        Assert.Equal((true, true), (leida.Asiste, leida.Personas[0].Celiaco));
        Assert.Equal(["Carla", "Leo", "Sol"], leida.Personas.Select(x => x.Nombre));

        Assert.Equal(HttpStatusCode.OK, (await CambiarRespuestaAsync(codigo, Voy("Carla", "Sol"))).StatusCode);
        Assert.Equal(["Carla", "Sol"], (await MiRespuestaAsync(codigo)).Personas.Select(x => x.Nombre));

        var noVa = NoVoy("Carla");
        noVa.Personas[0].Vegano = true;
        Assert.Equal(HttpStatusCode.OK, (await CambiarRespuestaAsync(codigo, noVa)).StatusCode);
        var final = await MiRespuestaAsync(codigo);
        Assert.Equal((false, false), (final.Asiste, Assert.Single(final.Personas).Vegano));
    }

    [Fact]
    public async Task Doble_envio()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        for (var intento = 1; intento <= 10; intento++)
        {
            var dto = Voy($"Invitado {intento}");

            var codigos = await Task.WhenAll(CodigoAsync(token, dto), CodigoAsync(token, dto));

            Assert.Equal(codigos[0], codigos[1]);
            Assert.Equal(intento, (await VerPanelAsync(dueno.Id, p.Id)).Respuestas.Count);
        }

        await CodigoAsync(token, Voy("Invitado 1"));
        Assert.Equal(11, (await VerPanelAsync(dueno.Id, p.Id)).Respuestas.Count);
    }

    [Fact]
    public async Task Validaciones()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var conflicto = Voy("Carla");
        conflicto.Personas[0].Vegano = conflicto.Personas[0].Vegetariano = true;
        var otraLarga = Voy("Carla");
        otraLarga.Personas[0].Otra = new string('a', 101);
        var noVaAcompanado = Voy("Carla", "Leo");
        noVaAcompanado.Asiste = false;
        var sinEnvio = Voy("Carla");
        sinEnvio.EnvioId = Guid.Empty;

        foreach (var dto in new[]
        {
            new ResponderDto { EnvioId = Guid.NewGuid(), Asiste = true, Personas = [null!] }, Voy("Car\0la"),
            Voy(), Voy(" "), Voy("Carla", ""), Voy(new string('a', 101)), conflicto, otraLarga, noVaAcompanado, sinEnvio,
            Voy(Enumerable.Range(0, 12).Select(i => $"P{i}").ToArray())
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await ResponderAsync(token, dto)).StatusCode);

        Assert.Empty((await VerPanelAsync(dueno.Id, p.Id)).Respuestas);
        await CodigoAsync(token, Voy(Enumerable.Range(0, 11).Select(i => $"P{i}").ToArray()));
    }

    [Fact]
    public async Task Texto_se_guarda_tal_cual()
    {
        var (_, _, token) = await CrearInvitacionAsync();

        var codigo = await CodigoAsync(token, Voy("<b>Zoë</b> 🎉"));

        Assert.Equal("<b>Zoë</b> 🎉", (await MiRespuestaAsync(codigo)).Personas[0].Nombre);
    }

    [Fact]
    public async Task Limite_de_personas()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        await Api.DbAsync(async db =>
        {
            var invitacion = await db.Invitaciones.SingleAsync(i => i.Token == token);
            db.InvitacionRespuestas.Add(new InvitacionRespuesta
            {
                InvitacionId = invitacion.Id,
                EnvioId = Guid.NewGuid(),
                Codigo = $"c{Guid.NewGuid():N}",
                Asiste = true,
                Personas = Enumerable.Range(0, 999).Select(i => new InvitacionPersona { Nombre = $"P{i}", Orden = i }).ToList()
            });
            return await db.SaveChangesAsync();
        });

        Assert.Equal(HttpStatusCode.Conflict, (await ResponderAsync(token, Voy("A", "B"))).StatusCode);
        var respuestas = await Task.WhenAll(ResponderAsync(token, Voy("A")), ResponderAsync(token, Voy("B")));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).Order());
        Assert.Equal(1000, (await VerPanelAsync(dueno.Id, p.Id)).Personas);
    }

    [Theory]
    [InlineData("Cerrada")]
    [InlineData("Pausada")]
    [InlineData("Finalizada")]
    public async Task Invitacion_cerrada(string estado)
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var codigo = await CodigoAsync(token, Voy("Carla"));
        var url = $"/propuestas/{p.Id}/invitacion";
        if (estado == "Cerrada")
            await PanelAsync(Api.ClientFor(dueno.Id).PutAsJsonAsync(url, new { abierta = false }));
        else if (estado == "Pausada")
            await Api.DbAsync(db => db.Reservas.Where(r => r.ServiceId == p.Salon.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.Confirmada, false)));
        else
            await Api.DbAsync(db => db.Propuestas.Where(x => x.Id == p.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FechaEvento, new DateOnly(2020, 1, 1))));

        var publica = (await Api.ClientFor(null).GetFromJsonAsync<InvitacionPublicaDto>($"/invitaciones/{token}"))!;
        Assert.Equal(estado, publica.Estado);
        Assert.NotNull(publica.Mensaje);
        Assert.Equal(HttpStatusCode.Conflict, (await ResponderAsync(token, Voy("Leo"))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CambiarRespuestaAsync(codigo, Voy("Leo"))).StatusCode);
        Assert.Equal("Carla", (await MiRespuestaAsync(codigo)).Personas[0].Nombre);

        if (estado != "Cerrada") return;
        await PanelAsync(Api.ClientFor(dueno.Id).PutAsJsonAsync(url, new { abierta = true }));
        await CodigoAsync(token, Voy("Leo"));
        Assert.Equal(HttpStatusCode.OK, (await CambiarRespuestaAsync(codigo, NoVoy("Carla"))).StatusCode);
    }

    [Fact]
    public async Task Renovar_conserva_respuestas()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var codigo = await CodigoAsync(token, Voy("Carla"));

        var clave = (await PublicaAsync(token)).Clave;

        var nuevo = (await PanelAsync(Api.ClientFor(dueno.Id).PostAsync($"/propuestas/{p.Id}/invitacion?renovar=true", null))).Token!;

        // El navegador reconoce la invitación aunque cambie el link, y así no invita a responder dos veces.
        Assert.Equal(clave, (await PublicaAsync(nuevo)).Clave);
        Assert.Equal(clave, (await MiRespuestaAsync(codigo)).Invitacion.Clave);
        var (_, _, otroToken) = await CrearInvitacionAsync();
        Assert.NotEqual(clave, (await PublicaAsync(otroToken)).Clave);

        await AssertNoDisponibleAsync($"/invitaciones/{token}");
        Assert.Equal(HttpStatusCode.NotFound, (await ResponderAsync(token, Voy("X"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CambiarRespuestaAsync(codigo, Voy("Carla", "Leo"))).StatusCode);
        await CodigoAsync(nuevo, Voy("Sofía"));
        Assert.Equal(3, (await VerPanelAsync(dueno.Id, p.Id)).Personas);
    }

    [Fact]
    public async Task Codigo_invalido_o_respuesta_quitada()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var codigo = await CodigoAsync(token, Voy("Carla"));
        var id = (await VerPanelAsync(dueno.Id, p.Id)).Respuestas[0].Id;
        await Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}/invitacion/respuestas/{id}");

        await AssertNoDisponibleAsync($"/invitaciones/respuestas/{codigo}");
        await AssertNoDisponibleAsync("/invitaciones/inexistente");
        Assert.Equal(HttpStatusCode.NotFound, (await CambiarRespuestaAsync(codigo, Voy("Carla"))).StatusCode);
    }

    [Fact]
    public async Task Aperturas()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        var (uno, dos) = (Guid.NewGuid(), Guid.NewGuid());
        Task<HttpResponseMessage> Abrir(Guid visitanteId, Guid? userId = null) =>
            Api.ClientFor(userId).PostAsJsonAsync($"/invitaciones/{token}/apertura", new { visitanteId });

        var respuestas = await Task.WhenAll(Abrir(uno), Abrir(uno), Abrir(uno), Abrir(dos));
        await Abrir(uno);
        await Abrir(Guid.NewGuid(), dueno.Id);

        Assert.All(respuestas, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        Assert.Equal(2, (await VerPanelAsync(dueno.Id, p.Id)).Aperturas);
    }

    [Fact]
    public async Task Aperturas_tienen_un_maximo()
    {
        var (dueno, p, token) = await CrearInvitacionAsync();
        await Api.DbAsync(db => db.Database.ExecuteSqlAsync($"""
            INSERT INTO "InvitacionAperturas" ("InvitacionId", "VisitanteId", "Fecha")
            SELECT i."Id", gen_random_uuid(), now() FROM "Invitaciones" i, generate_series(1, 4999) WHERE i."Token" = {token}
            """));

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.NoContent, (await Api.ClientFor(null)
                .PostAsJsonAsync($"/invitaciones/{token}/apertura", new { visitanteId = Guid.NewGuid() })).StatusCode);

        Assert.Equal(5000, (await VerPanelAsync(dueno.Id, p.Id)).Aperturas);
    }

    private async Task<InvitacionPublicaDto> PublicaAsync(string token) =>
        (await Api.ClientFor(null).GetFromJsonAsync<InvitacionPublicaDto>($"/invitaciones/{token}"))!;

    private async Task<MiRespuestaDto> MiRespuestaAsync(string codigo) =>
        (await Api.ClientFor(null).GetFromJsonAsync<MiRespuestaDto>($"/invitaciones/respuestas/{codigo}"))!;

    private Task<HttpResponseMessage> CambiarRespuestaAsync(string codigo, ResponderDto dto) =>
        Api.ClientFor(null).PutAsJsonAsync($"/invitaciones/respuestas/{codigo}", dto);

    private async Task AssertNoDisponibleAsync(string url)
    {
        var response = await Api.ClientFor(null).GetAsync(url);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("ya no est", await response.Content.ReadAsStringAsync());
    }
}

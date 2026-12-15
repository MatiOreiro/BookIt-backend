using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BookIt.Tests;

public class PropuestaAccesoTests(ApiFixture api) : PropuestaTestBase(api)
{
    [Fact]
    public async Task Link_publico_no_expone_datos_privados()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var token = await CrearLinkAsync(dueno.Id, p.Id);

        var json = await Api.ClientFor(null).GetStringAsync($"/propuestas/compartida/{token}");

        foreach (var privado in new[] { dueno.Email, dueno.Telefono, dueno.Id.ToString(), p.Id.ToString() })
            Assert.DoesNotContain(privado, json);
        var vista = JsonSerializer.Deserialize<PropuestaCompartidaDto>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(("Cumple", "Ana", 600m), (vista.Nombre, vista.DuenoNombre, vista.TotalEstimado));
        Assert.Equal(p.Salon.Id, vista.Salon.Id);
        Assert.Single(vista.Servicios);
        Assert.Null(vista.MiAcceso);
    }

    [Fact]
    public async Task Link_publico_con_token_de_sesion_invalido_funciona()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var token = await CrearLinkAsync(dueno.Id, p.Id);
        var client = Api.ClientFor(null);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "vencido");

        var vista = await client.GetFromJsonAsync<PropuestaCompartidaDto>($"/propuestas/compartida/{token}");

        Assert.Null(vista!.MiAcceso);
    }

    [Fact]
    public async Task Link_publico_muestra_inactivos()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var token = await CrearLinkAsync(dueno.Id, p.Id);
        var servicioId = p.Servicios[0].Id;
        await Api.DbAsync(db => db.Services.Where(s => s.Id == servicioId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Activo, false)));

        Assert.False(Assert.Single((await CompartidaAsync(null, token)).Servicios).Activo);
    }

    [Fact]
    public async Task Link_estable_renovable_y_desactivable()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var primero = await CrearLinkAsync(dueno.Id, p.Id);
        Assert.Equal(primero, await CrearLinkAsync(dueno.Id, p.Id));
        Assert.True(primero.Length >= 22, "El código debe tener al menos 128 bits.");

        var renovado = await CrearLinkAsync(dueno.Id, p.Id, renovar: true);
        Assert.NotEqual(primero, renovado);
        await AssertLinkNoDisponibleAsync(primero);
        await CompartidaAsync(null, renovado);

        Assert.Equal(HttpStatusCode.NoContent, (await Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}/link")).StatusCode);
        await AssertLinkNoDisponibleAsync(renovado);
        Assert.Equal(1, (await VerAsync(dueno.Id, p.Id)).Version);
    }

    [Fact]
    public async Task Crear_link_a_la_vez_devuelve_siempre_el_vigente()
    {
        for (var intento = 0; intento < 10; intento++)
        {
            var (dueno, p) = await CrearPropuestaAsync();

            var tokens = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => CrearLinkAsync(dueno.Id, p.Id)));

            await CompartidaAsync(null, Assert.Single(tokens.Distinct()));
        }
    }

    [Fact]
    public async Task Colaborador_conserva_acceso_sin_link()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await CrearLinkAsync(dueno.Id, p.Id);
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);

        await Api.ClientFor(dueno.Id).DeleteAsync($"/propuestas/{p.Id}/link");

        Assert.Equal("colaborador", (await VerAsync(colaborador.Id, p.Id)).Rol);
    }

    [Fact]
    public async Task Pedir_acceso()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var token = await CrearLinkAsync(dueno.Id, p.Id);
        var url = $"/propuestas/compartida/{token}/solicitar-acceso";
        var user = await Api.CreateUserAsync("Bruno");

        Assert.Equal(HttpStatusCode.Unauthorized, (await Api.ClientFor(null).PostAsync(url, null)).StatusCode);

        var simultaneos = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Api.ClientFor(user.Id).PostAsync(url, null)));
        Assert.All(simultaneos, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal("Pendiente", (await CompartidaAsync(user.Id, token)).MiAcceso);
        Assert.Null((await CompartidaAsync(user.Id, token)).PropuestaId);

        Assert.Equal(HttpStatusCode.OK, (await Api.ClientFor(dueno.Id).PostAsync(url, null)).StatusCode);
        var vistaDueno = await CompartidaAsync(dueno.Id, token);
        Assert.Equal(("dueño", (Guid?)p.Id), (vistaDueno.MiAcceso, vistaDueno.PropuestaId));

        var pedido = Assert.Single((await VerAsync(dueno.Id, p.Id)).Colaboradores);
        Assert.Equal((user.Id, user.Email, "Pendiente"), (pedido.UserId, pedido.Email, pedido.Estado));
    }

    [Fact]
    public async Task Dueno_resuelve_pedidos()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var token = await CrearLinkAsync(dueno.Id, p.Id);
        var user = await Api.CreateUserAsync("Bruno");
        await Api.ClientFor(user.Id).PostAsync($"/propuestas/compartida/{token}/solicitar-acceso", null);

        Assert.Equal(HttpStatusCode.OK, await ResolverAsync(dueno.Id, p.Id, user.Id, aceptar: false));
        Assert.Equal(HttpStatusCode.Forbidden, (await Api.ClientFor(user.Id).GetAsync($"/propuestas/{p.Id}")).StatusCode);

        await Api.ClientFor(user.Id).PostAsync($"/propuestas/compartida/{token}/solicitar-acceso", null);
        Assert.Equal("Rechazado", (await CompartidaAsync(user.Id, token)).MiAcceso);

        Assert.Equal(HttpStatusCode.OK, await ResolverAsync(dueno.Id, p.Id, user.Id, aceptar: true));
        Assert.Equal((Guid?)p.Id, (await CompartidaAsync(user.Id, token)).PropuestaId);
        Assert.Equal(HttpStatusCode.OK, (await Api.ClientFor(user.Id)
            .PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre = "Boda", version = 1 })).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, await ResolverAsync(dueno.Id, p.Id, Guid.NewGuid(), aceptar: true));
    }

    [Fact]
    public async Task Quitar_acceso_es_inmediato()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        var token = await CrearLinkAsync(dueno.Id, p.Id);
        var user = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        await VerAsync(user.Id, p.Id);

        Assert.Equal(HttpStatusCode.NoContent, (await Api.ClientFor(dueno.Id)
            .DeleteAsync($"/propuestas/{p.Id}/colaboradores/{user.Id}")).StatusCode);

        var client = Api.ClientFor(user.Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/propuestas/{p.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client
            .PutAsJsonAsync($"/propuestas/{p.Id}", new { nombre = "X", version = 1 })).StatusCode);
        await client.PostAsync($"/propuestas/compartida/{token}/solicitar-acceso", null);
        Assert.Equal("Pendiente", (await CompartidaAsync(user.Id, token)).MiAcceso);
    }

    [Fact]
    public async Task Solo_el_dueno_administra()
    {
        var (_, p) = await CrearPropuestaAsync();
        var colaborador = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Aceptado);
        var pendiente = await AgregarColaboradorAsync(p.Id, EstadoColaborador.Pendiente);
        var client = Api.ClientFor(colaborador.Id);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/propuestas/{p.Id}/link", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/propuestas/{p.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, await ResolverAsync(colaborador.Id, p.Id, pendiente.Id, aceptar: true));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/propuestas/{p.Id}/colaboradores/{pendiente.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/propuestas/{p.Id}")).StatusCode);
    }

    private async Task<string> CrearLinkAsync(Guid userId, Guid propuestaId, bool renovar = false)
    {
        var response = await Api.ClientFor(userId).PostAsync($"/propuestas/{propuestaId}/link?renovar={renovar}", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("shareToken").GetString()!;
    }

    private async Task<PropuestaCompartidaDto> CompartidaAsync(Guid? userId, string token) =>
        (await Api.ClientFor(userId).GetFromJsonAsync<PropuestaCompartidaDto>($"/propuestas/compartida/{token}"))!;

    private async Task<HttpStatusCode> ResolverAsync(Guid userId, Guid propuestaId, Guid colaboradorId, bool aceptar) =>
        (await Api.ClientFor(userId).PutAsJsonAsync($"/propuestas/{propuestaId}/colaboradores/{colaboradorId}", new { aceptar })).StatusCode;

    private async Task AssertLinkNoDisponibleAsync(string token)
    {
        var response = await Api.ClientFor(null).GetAsync($"/propuestas/compartida/{token}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("ya no est", await response.Content.ReadAsStringAsync());
    }
}

using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;

namespace BookIt.Tests;

public abstract class InvitacionTestBase(ApiFixture api) : PropuestaTestBase(api)
{
    protected async Task<(User Dueno, PropuestaDto Propuesta, string Token)> CrearInvitacionAsync()
    {
        var (dueno, p) = await CrearPropuestaAsync();
        await ReservarItemAsync(p.Id, p.Salon.ItemId, confirmada: true, monto: 48765);
        var panel = await PanelAsync(Api.ClientFor(dueno.Id).PostAsync($"/propuestas/{p.Id}/invitacion", null));
        return (dueno, p, panel.Token!);
    }

    protected static async Task<PanelInvitacionDto> PanelAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<PanelInvitacionDto>())!;
    }

    protected Task<PanelInvitacionDto> VerPanelAsync(Guid userId, Guid propuestaId) =>
        PanelAsync(Api.ClientFor(userId).GetAsync($"/propuestas/{propuestaId}/invitacion"));

    protected static ResponderDto Voy(params string[] nombres) =>
        new() { EnvioId = Guid.NewGuid(), Asiste = true, Personas = nombres.Select(n => new PersonaDto { Nombre = n }).ToList() };

    protected static ResponderDto NoVoy(string nombre) =>
        new() { EnvioId = Guid.NewGuid(), Asiste = false, Personas = [new PersonaDto { Nombre = nombre }] };

    protected Task<HttpResponseMessage> ResponderAsync(string token, ResponderDto dto) =>
        Api.ClientFor(null).PostAsJsonAsync($"/invitaciones/{token}/respuestas", dto);

    protected async Task<string> CodigoAsync(string token, ResponderDto dto)
    {
        var response = await ResponderAsync(token, dto);
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["codigo"];
    }
}

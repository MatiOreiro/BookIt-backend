using System.Net.Http.Json;
using BookIt.API.DTOs;
using BookIt.API.Models;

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
}

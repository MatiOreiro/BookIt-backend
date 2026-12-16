using System.Net;
using System.Text.Json;
using BookIt.API.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace BookIt.Tests;

[Collection("api")]
public class AsistenteInvitadosTests(ApiFixture api)
{
    [Theory]
    [InlineData("150", 150)]
    [InlineData("\"150\"", 150)]
    [InlineData("0", null)]
    [InlineData("-5", null)]
    [InlineData("\"100-200\"", null)]
    [InlineData("null", null)]
    public async Task Devuelve_la_cantidad_exacta_de_invitados(string guests, int? esperado)
    {
        var contenido = $$"""{ "guests": {{guests}}, "maxPrice": 40000 }""";
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GroqSettings:ApiKey"] = "prueba" }).Build();

        var filtros = await api.DbAsync(db => new AssistantService(
            new HttpClient(new RespuestaFija(contenido)), config, db, NullLogger<AssistantService>.Instance)
            .GenerateFiltersAsync("somos 150"));

        Assert.Equal(esperado?.ToString(), filtros.Guests?.ToString());
        Assert.Equal(40000, filtros.MaxPrice); // una cantidad rara no descarta el resto
    }

    private class RespuestaFija(string contenido) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = contenido } } } }))
            });
    }
}

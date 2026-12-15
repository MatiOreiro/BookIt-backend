using System.Net;

namespace BookIt.Tests;

[Collection("api")]
public class SmokeTests(ApiFixture api)
{
    [Fact]
    public async Task Mis_propuestas_requiere_sesion_y_empieza_vacia()
    {
        var user = await api.CreateUserAsync("Ana");

        var anonimo = await api.ClientFor(null).GetAsync("/propuestas/mis-propuestas");
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);
        Assert.Equal("[]", await api.ClientFor(user.Id).GetStringAsync("/propuestas/mis-propuestas"));
    }
}

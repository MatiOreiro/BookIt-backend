using System.Net;
using System.Net.Http.Json;
using BookIt.API.DTOs;

namespace BookIt.Tests;

[Collection("api")]
public class RubrosTests(ApiFixture api)
{
    private static readonly string[] Nombres =
    [
        "Animación", "Catering", "Decoración", "Flores", "Fotografía",
        "Música", "Pastelería", "Seguridad", "Sonido e iluminación", "Transporte"
    ];

    [Fact]
    public async Task Tags_devuelve_los_diez_rubros()
    {
        Assert.Equal(Nombres, (await RubrosAsync()).Select(t => t.Nombre).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Crear_servicio_con_rubro_lo_devuelve()
    {
        var rubro = await RubroAsync("Catering");
        var client = await ClienteAsync();

        var creado = await CrearAsync(client, "Servicio", [rubro]);

        Assert.Equal("Catering", Assert.Single(creado.Tags).Nombre);
        var activos = await client.GetFromJsonAsync<List<ServiceDto>>("/services/active");
        Assert.Equal(rubro, Assert.Single(activos!.Single(s => s.Id == creado.Id).Tags).Id);
        var uno = await client.GetFromJsonAsync<ServiceDto>($"/services/{creado.Id}");
        Assert.Equal(rubro, Assert.Single(uno!.Tags).Id);
        var propios = await client.GetFromJsonAsync<List<ServiceDto>>($"/services/vendor/{creado.VendorId}");
        Assert.Equal(rubro, Assert.Single(Assert.Single(propios!).Tags).Id);
    }

    [Fact]
    public async Task Crear_servicio_sin_rubro_o_con_dos_da_400()
    {
        var client = await ClienteAsync();
        await RechazaAsync(client, "Servicio", null, "Elegí un rubro para el servicio.");
        await RechazaAsync(client, "Servicio", [], "Elegí un rubro para el servicio.");
        await RechazaAsync(client, "Servicio", [await RubroAsync("Flores"), await RubroAsync("Música")], "Elegí un rubro para el servicio.");
    }

    [Fact]
    public async Task Rubro_inexistente_da_400() =>
        await RechazaAsync(await ClienteAsync(), "Servicio", [Guid.NewGuid()], "El rubro elegido no existe.");

    [Fact]
    public async Task Salon_con_rubro_da_400() =>
        await RechazaAsync(await ClienteAsync(), "Salón", [await RubroAsync("Flores")], "Un salón no lleva rubro.");

    [Fact]
    public async Task Salon_sin_rubro_se_crea() =>
        Assert.Empty((await CrearAsync(await ClienteAsync(), "Salón", null)).Tags);

    [Fact]
    public async Task Editar_sin_TagIds_conserva_el_rubro()
    {
        var client = await ClienteAsync();
        var creado = await CrearAsync(client, "Servicio", [await RubroAsync("Flores")]);
        Assert.Equal("Flores", Assert.Single((await EditarAsync(client, creado.Id, "Servicio", null)).Tags).Nombre);
    }

    [Fact]
    public async Task Editar_con_otro_TagIds_lo_reemplaza()
    {
        var client = await ClienteAsync();
        var creado = await CrearAsync(client, "Servicio", [await RubroAsync("Flores")]);
        Assert.Equal("Música", Assert.Single((await EditarAsync(client, creado.Id, "Servicio", [await RubroAsync("Música")])).Tags).Nombre);
    }

    [Fact]
    public async Task Editar_un_servicio_a_salon_le_quita_el_rubro()
    {
        var client = await ClienteAsync();
        var creado = await CrearAsync(client, "Servicio", [await RubroAsync("Flores")]);
        Assert.Empty((await EditarAsync(client, creado.Id, "Salón", null)).Tags);
    }

    private async Task<List<TagDto>> RubrosAsync() =>
        (await api.ClientFor(null).GetFromJsonAsync<List<TagDto>>("/tags"))!;

    private async Task<Guid> RubroAsync(string nombre) => (await RubrosAsync()).Single(t => t.Nombre == nombre).Id;

    private async Task<HttpClient> ClienteAsync() => api.ClientFor((await api.CreateUserAsync("Vendedor")).Id);

    private async Task<object> CuerpoAsync(string tipo, Guid[]? tagIds)
    {
        var barrio = await api.DbAsync(db => Task.FromResult(db.Barrios.First()));
        return new
        {
            nombre = "Servicio de prueba",
            descripcion = "Una descripción suficiente",
            ubicacion = "Montevideo",
            tipoServicio = tipo,
            precioMinimo = 100,
            precioMaximo = 200,
            capacidad = 50,
            direccion = new { departamentoId = barrio.DepartamentoId, barrioId = barrio.Id, calle = "Calle 123" },
            tagIds
        };
    }

    private async Task<ServiceDto> CrearAsync(HttpClient client, string tipo, Guid[]? tagIds)
    {
        var response = await client.PostAsJsonAsync("/services", await CuerpoAsync(tipo, tagIds));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ServiceDto>())!;
    }

    private async Task<ServiceDto> EditarAsync(HttpClient client, Guid id, string tipo, Guid[]? tagIds)
    {
        var response = await client.PutAsJsonAsync($"/services/{id}", await CuerpoAsync(tipo, tagIds));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ServiceDto>())!;
    }

    private async Task RechazaAsync(HttpClient client, string tipo, Guid[]? tagIds, string mensaje)
    {
        var response = await client.PostAsJsonAsync("/services", await CuerpoAsync(tipo, tagIds));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(mensaje, System.Text.RegularExpressions.Regex.Unescape(await response.Content.ReadAsStringAsync()));
    }
}

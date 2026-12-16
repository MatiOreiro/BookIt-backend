using BookIt.API.DTOs;
using BookIt.API.Models;
using BookIt.API.Services;

namespace BookIt.Tests;

public class InvitacionReglasTests
{
    private static readonly List<InvitacionPersona> Personas =
    [
        new(), new(), new(),
        new() { Vegetariano = true }, new() { Vegetariano = true },
        new() { Vegetariano = true, NoAlcohol = true },
        new() { Celiaco = true, Otra = "Maní" }
    ];

    [Fact]
    public void Grupos_cuentan_a_cada_persona_una_vez()
    {
        var grupos = InvitacionResumen.GetGrupos(Personas);

        Assert.Equal([("ninguna", 3), ("vegetariano", 2), ("varias", 2)], grupos.Select(g => (g.Clave, g.Cantidad)));
        Assert.Equal(Personas.Count, grupos.Sum(g => g.Cantidad));
        Assert.Empty(InvitacionResumen.GetGrupos([]));
    }

    [Fact]
    public void Totales_cuentan_cada_excepcion() =>
        Assert.Equal(
            [("noAlcohol", 1), ("vegetariano", 3), ("vegano", 0), ("celiaco", 1), ("otra", 1)],
            InvitacionResumen.GetTotales(Personas).Select(g => (g.Clave, g.Cantidad)));

    [Theory]
    // 20/03/2027 23:59 y 21/03/2027 00:00 en Uruguay
    [InlineData(true, true, "2027-03-21T02:59:00Z", EstadoInvitacion.Abierta)]
    [InlineData(true, true, "2027-03-21T03:00:00Z", EstadoInvitacion.Finalizada)]
    [InlineData(false, true, "2027-03-01T00:00:00Z", EstadoInvitacion.Cerrada)]
    [InlineData(true, false, "2027-03-01T00:00:00Z", EstadoInvitacion.Pausada)]
    [InlineData(false, false, "2027-03-01T00:00:00Z", EstadoInvitacion.Pausada)]
    [InlineData(false, false, "2027-04-01T00:00:00Z", EstadoInvitacion.Finalizada)]
    public void Estado_de_la_invitacion(bool abierta, bool confirmada, string ahora, EstadoInvitacion esperado)
    {
        var invitacion = new Invitacion
        {
            Abierta = abierta,
            Propuesta = new Propuesta
            {
                FechaEvento = new DateOnly(2027, 3, 20),
                Items = [new PropuestaItem { EsSalon = true, Reserva = new Reserva { Confirmada = confirmada } }]
            }
        };

        Assert.Equal(esperado, invitacion.GetEstado(DateTime.Parse(ahora).ToUniversalTime()));
    }
}

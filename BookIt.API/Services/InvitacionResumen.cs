using BookIt.API.DTOs;
using BookIt.API.Models;

namespace BookIt.API.Services;

public static class InvitacionResumen
{
    private static readonly (string Clave, string Etiqueta, Func<InvitacionPersona, bool> Tiene)[] Excepciones =
    [
        ("noAlcohol", "No toman alcohol", p => p.NoAlcohol),
        ("vegetariano", "Vegetarianos", p => p.Vegetariano),
        ("vegano", "Veganos", p => p.Vegano),
        ("celiaco", "Celíacos", p => p.Celiaco),
        ("otra", "Otra", p => p.Otra != null)
    ];

    /// <summary>Grupos excluyentes para el gráfico: cada persona cuenta una sola vez.</summary>
    public static List<GrupoDto> GetGrupos(IEnumerable<InvitacionPersona> personas)
    {
        var porClave = personas.GroupBy(GetClave).ToDictionary(g => g.Key, g => g.Count());

        return Excepciones.Select(e => (e.Clave, e.Etiqueta))
            .Prepend(("ninguna", "Sin excepciones"))
            .Append(("varias", "Más de una"))
            .Select(g => new GrupoDto { Clave = g.Item1, Etiqueta = g.Item2, Cantidad = porClave.GetValueOrDefault(g.Item1) })
            .Where(g => g.Cantidad > 0)
            .ToList();
    }

    /// <summary>Total de cada excepción: una persona puede figurar en más de uno.</summary>
    public static List<GrupoDto> GetTotales(IReadOnlyCollection<InvitacionPersona> personas) => Excepciones
        .Select(e => new GrupoDto { Clave = e.Clave, Etiqueta = e.Etiqueta, Cantidad = personas.Count(e.Tiene) })
        .ToList();

    private static string GetClave(InvitacionPersona persona)
    {
        var propias = Excepciones.Where(e => e.Tiene(persona)).Select(e => e.Clave).ToList();
        return propias.Count switch { 0 => "ninguna", 1 => propias[0], _ => "varias" };
    }
}

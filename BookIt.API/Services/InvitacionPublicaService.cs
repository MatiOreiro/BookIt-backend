using System.Security.Cryptography;
using BookIt.API.Data;
using BookIt.API.DTOs;
using BookIt.API.Infrastructure;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookIt.API.Services;

public class InvitacionPublicaService : IInvitacionPublicaService
{
    private const int MaxPersonas = 1000;
    private const int MaxAperturas = 5000;
    private readonly ApplicationDbContext _context;
    private readonly IDisponibilidadService _disponibilidad;

    public InvitacionPublicaService(ApplicationDbContext context, IDisponibilidadService disponibilidad)
    {
        _context = context;
        _disponibilidad = disponibilidad;
    }

    public async Task<InvitacionPublicaDto> GetAsync(string token) =>
        MapInvitacion(await ConEvento().FirstOrDefaultAsync(i => i.Token == token) ?? throw NoDisponible());

    public async Task RegistrarAperturaAsync(string token, Guid visitanteId, Guid? userId)
    {
        var invitacion = await _context.Invitaciones
            .Where(i => i.Token == token)
            .Select(i => new { i.Id, i.Propuesta!.UserId })
            .FirstOrDefaultAsync() ?? throw NoDisponible();

        if (invitacion.UserId == userId)
            return;
        if (visitanteId == Guid.Empty)
            throw new ArgumentException("Falta el identificador del navegador.");

        // El link es público: sin un máximo, cualquiera podría llenar la tabla.
        if (await _context.InvitacionAperturas.CountAsync(a => a.InvitacionId == invitacion.Id) >= MaxAperturas)
            return;

        await _context.Database.ExecuteSqlAsync($"""
            INSERT INTO "InvitacionAperturas" ("InvitacionId", "VisitanteId", "Fecha")
            VALUES ({invitacion.Id}, {visitanteId}, {DateTime.UtcNow})
            ON CONFLICT DO NOTHING
            """);
    }

    public async Task<string> ResponderAsync(string token, ResponderDto dto)
    {
        if (dto.EnvioId == Guid.Empty)
            throw new ArgumentException("Falta el identificador del envío.");
        var personas = BuildPersonas(dto);

        var id = await _context.Invitaciones.Where(i => i.Token == token).Select(i => (Guid?)i.Id).FirstOrDefaultAsync()
            ?? throw NoDisponible();
        await using var transaction = await _context.Database.BeginTransactionAsync();
        await _disponibilidad.LockAsync([id]);

        var yaGuardado = await _context.InvitacionRespuestas
            .Where(r => r.InvitacionId == id && r.EnvioId == dto.EnvioId)
            .Select(r => r.Codigo)
            .FirstOrDefaultAsync();
        if (yaGuardado != null)
            return yaGuardado;

        // Se vuelve a buscar por código: pudo renovarse mientras esperaba.
        EnsureAbierta(await ConEvento().FirstOrDefaultAsync(i => i.Token == token) ?? throw NoDisponible());
        await EnsureHayLugarAsync(id, personas.Count, excludeRespuestaId: null);

        var respuesta = new InvitacionRespuesta
        {
            InvitacionId = id,
            EnvioId = dto.EnvioId,
            Codigo = CodigoAleatorio.Nuevo(),
            Asiste = dto.Asiste,
            Personas = personas
        };
        _context.InvitacionRespuestas.Add(respuesta);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return respuesta.Codigo;
    }

    public async Task<MiRespuestaDto> GetRespuestaAsync(string codigo)
    {
        var respuesta = await _context.InvitacionRespuestas.AsNoTracking()
            .Include(r => r.Personas)
            .FirstOrDefaultAsync(r => r.Codigo == codigo) ?? throw NoDisponible();
        var invitacion = await ConEvento().FirstOrDefaultAsync(i => i.Id == respuesta.InvitacionId) ?? throw NoDisponible();

        return new MiRespuestaDto
        {
            Invitacion = MapInvitacion(invitacion),
            Asiste = respuesta.Asiste,
            Personas = MapPersonas(respuesta)
        };
    }

    public async Task<MiRespuestaDto> CambiarRespuestaAsync(string codigo, ResponderDto dto)
    {
        var personas = BuildPersonas(dto);

        var invitacionId = await _context.InvitacionRespuestas.Where(r => r.Codigo == codigo)
            .Select(r => (Guid?)r.InvitacionId).FirstOrDefaultAsync() ?? throw NoDisponible();
        await using (var transaction = await _context.Database.BeginTransactionAsync())
        {
            await _disponibilidad.LockAsync([invitacionId]);
            EnsureAbierta(await ConEvento().FirstOrDefaultAsync(i => i.Id == invitacionId) ?? throw NoDisponible());

            var respuesta = await _context.InvitacionRespuestas
                .Include(r => r.Personas)
                .FirstOrDefaultAsync(r => r.Codigo == codigo) ?? throw NoDisponible();
            await EnsureHayLugarAsync(invitacionId, personas.Count, respuesta.Id);

            _context.InvitacionPersonas.RemoveRange(respuesta.Personas);
            personas.ForEach(p => p.RespuestaId = respuesta.Id);
            _context.InvitacionPersonas.AddRange(personas);
            respuesta.Asiste = dto.Asiste;
            respuesta.FechaActualizacion = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }

        return await GetRespuestaAsync(codigo);
    }

    public static List<PersonaDto> MapPersonas(InvitacionRespuesta respuesta) => respuesta.Personas
        .OrderBy(p => p.Orden)
        .Select(p => new PersonaDto
        {
            Nombre = p.Nombre,
            NoAlcohol = p.NoAlcohol,
            Vegetariano = p.Vegetariano,
            Vegano = p.Vegano,
            Celiaco = p.Celiaco,
            Otra = p.Otra
        }).ToList();

    private static List<InvitacionPersona> BuildPersonas(ResponderDto dto)
    {
        if (dto.Personas.Any(p => p is null || TieneControl(p.Nombre) || TieneControl(p.Otra)))
            throw new ArgumentException("Hay datos con caracteres no válidos.");
        if (!dto.Asiste && dto.Personas.Count > 1)
            throw new ArgumentException("Si no vas, no podés sumar acompañantes.");
        if (dto.Personas.Any(p => p is { Vegetariano: true, Vegano: true }))
            throw new ArgumentException("Elegí vegetariano o vegano, no los dos.");

        return dto.Personas.Select((p, orden) => new InvitacionPersona
        {
            Nombre = p.Nombre.Trim(),
            EsTitular = orden == 0,
            Orden = orden,
            // De quien no va se guarda solo el nombre.
            NoAlcohol = dto.Asiste && p.NoAlcohol,
            Vegetariano = dto.Asiste && p.Vegetariano,
            Vegano = dto.Asiste && p.Vegano,
            Celiaco = dto.Asiste && p.Celiaco,
            Otra = dto.Asiste && !string.IsNullOrWhiteSpace(p.Otra) ? p.Otra.Trim() : null
        }).ToList();
    }

    private static bool TieneControl(string? texto) => texto != null && texto.Any(char.IsControl);

    private static void EnsureAbierta(Invitacion invitacion)
    {
        if (invitacion.GetEstado(DateTime.UtcNow).GetMensaje() is { } mensaje)
            throw new InvalidOperationException(mensaje);
    }

    private async Task EnsureHayLugarAsync(Guid invitacionId, int nuevas, Guid? excludeRespuestaId)
    {
        var anotadas = await _context.InvitacionRespuestas
            .Where(r => r.InvitacionId == invitacionId && r.Id != excludeRespuestaId)
            .SumAsync(r => r.Personas.Count);
        if (anotadas + nuevas > MaxPersonas)
            throw new InvalidOperationException("La lista de invitados está completa. Contactá al organizador.");
    }

    private IQueryable<Invitacion> ConEvento() => _context.Invitaciones
        .AsNoTracking()
        .Include(i => i.Propuesta).ThenInclude(p => p!.User)
        .Include(i => i.Propuesta).ThenInclude(p => p!.Items).ThenInclude(i => i.Reserva)
        .Include(i => i.Propuesta).ThenInclude(p => p!.Items).ThenInclude(i => i.Service)
            .ThenInclude(s => s!.DireccionCompleta).ThenInclude(d => d!.Barrio)
        .Include(i => i.Propuesta).ThenInclude(p => p!.Items).ThenInclude(i => i.Service)
            .ThenInclude(s => s!.DireccionCompleta).ThenInclude(d => d!.Departamento);

    private static InvitacionPublicaDto MapInvitacion(Invitacion invitacion)
    {
        var propuesta = invitacion.Propuesta!;
        var salon = propuesta.Items.Single(i => i.EsSalon);
        var estado = invitacion.GetEstado(DateTime.UtcNow);

        return new InvitacionPublicaDto
        {
            Clave = Convert.ToHexString(SHA256.HashData(invitacion.Id.ToByteArray()))[..32],
            Nombre = propuesta.Nombre,
            Organizador = propuesta.User?.Nombre ?? string.Empty,
            Fecha = propuesta.FechaEvento,
            Hora = salon.Reserva == null ? null : HorarioUruguay.ToHoraLocal(salon.Reserva.FechaReservaCliente),
            Salon = salon.Service!.Nombre,
            Direccion = FormatDireccion(salon.Service),
            Estado = estado.ToString(),
            Mensaje = estado.GetMensaje()
        };
    }

    private static string FormatDireccion(Service salon) => salon.DireccionCompleta is { } d
        ? string.Join(", ", new[] { d.Calle, d.Barrio?.Nombre, d.Departamento?.Nombre }.Where(x => !string.IsNullOrWhiteSpace(x)))
        : salon.Ubicacion;

    private static KeyNotFoundException NoDisponible() => new("Esta invitación ya no está disponible.");
}

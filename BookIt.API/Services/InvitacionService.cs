using BookIt.API.Data;
using BookIt.API.DTOs;
using BookIt.API.Infrastructure;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookIt.API.Services;

public class InvitacionService : IInvitacionService
{
    private readonly ApplicationDbContext _context;
    private readonly IDisponibilidadService _disponibilidad;

    public InvitacionService(ApplicationDbContext context, IDisponibilidadService disponibilidad)
    {
        _context = context;
        _disponibilidad = disponibilidad;
    }

    public async Task<PanelInvitacionDto> GetPanelAsync(Guid ownerId, Guid propuestaId)
    {
        var propuesta = await GetOwnedAsync(ownerId, propuestaId);
        var salon = propuesta.Items.Single(i => i.EsSalon);
        var panel = new PanelInvitacionDto
        {
            Nombre = propuesta.Nombre,
            Fecha = propuesta.FechaEvento,
            Hora = salon.Reserva == null ? null : HorarioUruguay.ToHoraLocal(salon.Reserva.FechaReservaCliente),
            Capacidad = salon.Service!.Capacidad,
            Estado = propuesta.GetEstado() == EstadoPropuesta.Confirmada ? "SinCrear" : "NoDisponible"
        };

        if (propuesta.Invitacion is not { } invitacion)
            return panel;

        var respuestas = await _context.InvitacionRespuestas.AsNoTracking()
            .Include(r => r.Personas)
            .Where(r => r.InvitacionId == invitacion.Id)
            .OrderByDescending(r => r.FechaRespuesta)
            .ToListAsync();
        var asistentes = respuestas.Where(r => r.Asiste).SelectMany(r => r.Personas).ToList();
        var repetidos = respuestas.SelectMany(r => r.Personas)
            .GroupBy(p => p.Nombre, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .SelectMany(g => g.Select(p => p.RespuestaId))
            .ToHashSet();

        panel.Token = invitacion.Token;
        panel.Abierta = invitacion.Abierta;
        panel.Estado = invitacion.GetEstado(DateTime.UtcNow).ToString();
        panel.Aperturas = await _context.InvitacionAperturas.CountAsync(a => a.InvitacionId == invitacion.Id);
        panel.Aceptaron = respuestas.Count(r => r.Asiste);
        panel.NoVan = respuestas.Count(r => !r.Asiste);
        panel.Personas = asistentes.Count;
        panel.Grupos = InvitacionResumen.GetGrupos(asistentes);
        panel.Totales = InvitacionResumen.GetTotales(asistentes);
        panel.Respuestas = respuestas.Select(r => new RespuestaPanelDto
        {
            Id = r.Id,
            Asiste = r.Asiste,
            Fecha = r.FechaRespuesta,
            NombreRepetido = repetidos.Contains(r.Id),
            Personas = InvitacionPublicaService.MapPersonas(r)
        }).ToList();
        return panel;
    }

    public async Task<PanelInvitacionDto> GetOrCreateAsync(Guid ownerId, Guid propuestaId, bool renovar)
    {
        await using (var transaction = await _context.Database.BeginTransactionAsync())
        {
            await _disponibilidad.LockAsync([propuestaId]);
            var propuesta = await GetOwnedAsync(ownerId, propuestaId);

            if (propuesta.Invitacion == null)
            {
                if (propuesta.GetEstado() != EstadoPropuesta.Confirmada)
                    throw new ArgumentException("Podés invitar cuando el salón haya aceptado la reserva.");

                _context.Invitaciones.Add(new Invitacion { PropuestaId = propuestaId, Token = CodigoAleatorio.Nuevo() });
                await _context.SaveChangesAsync();
            }
            else if (renovar)
            {
                var token = CodigoAleatorio.Nuevo();
                await _context.Invitaciones.Where(i => i.PropuestaId == propuestaId)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.Token, token));
            }

            await transaction.CommitAsync();
        }

        return await GetPanelAsync(ownerId, propuestaId);
    }

    public async Task<PanelInvitacionDto> SetAbiertaAsync(Guid ownerId, Guid propuestaId, bool abierta)
    {
        await GetOwnedAsync(ownerId, propuestaId);
        var cambiadas = await _context.Invitaciones.Where(i => i.PropuestaId == propuestaId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Abierta, abierta));

        return cambiadas == 0
            ? throw new KeyNotFoundException("La invitación todavía no se creó.")
            : await GetPanelAsync(ownerId, propuestaId);
    }

    public async Task RemoveRespuestaAsync(Guid ownerId, Guid propuestaId, Guid respuestaId)
    {
        await GetOwnedAsync(ownerId, propuestaId);
        var quitadas = await _context.InvitacionRespuestas
            .Where(r => r.Id == respuestaId && r.Invitacion!.PropuestaId == propuestaId)
            .ExecuteDeleteAsync();
        if (quitadas == 0)
            throw new KeyNotFoundException("Esa respuesta ya no está en la lista.");
    }

    private async Task<Propuesta> GetOwnedAsync(Guid ownerId, Guid propuestaId)
    {
        var propuesta = await _context.Propuestas.AsNoTracking()
            .Include(p => p.Invitacion)
            .Include(p => p.Items).ThenInclude(i => i.Service)
            .Include(p => p.Items).ThenInclude(i => i.Reserva)
            .FirstOrDefaultAsync(p => p.Id == propuestaId)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");

        if (propuesta.UserId != ownerId)
            throw new UnauthorizedAccessException("Solo el dueño puede ver la lista de invitados.");

        // El estado de la invitación depende de los datos de la propuesta.
        if (propuesta.Invitacion != null)
            propuesta.Invitacion.Propuesta = propuesta;
        return propuesta;
    }
}

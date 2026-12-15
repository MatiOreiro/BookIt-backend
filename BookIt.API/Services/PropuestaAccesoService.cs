using System.Security.Cryptography;
using BookIt.API.Data;
using BookIt.API.DTOs;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookIt.API.Services;

public class PropuestaAccesoService : IPropuestaAccesoService
{
    private const string Dueno = "dueño";
    private readonly ApplicationDbContext _context;

    public PropuestaAccesoService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<string> GetOrCreateLinkAsync(Guid ownerId, Guid propuestaId, bool renovar)
    {
        var propuesta = await GetOwnedAsync(ownerId, propuestaId);
        if (propuesta.ShareToken != null && !renovar)
            return propuesta.ShareToken;

        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(24));
        if (renovar)
        {
            await SetTokenAsync(propuestaId, token);
            return token;
        }

        // Si otro pedido creó el link a la vez, vale el que quedó guardado.
        var creado = await _context.Propuestas
            .Where(p => p.Id == propuestaId && p.ShareToken == null)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.ShareToken, token));
        return creado == 1
            ? token
            : (await GetOwnedAsync(ownerId, propuestaId)).ShareToken
                ?? throw new InvalidOperationException("El link se desactivó mientras se creaba. Intentá de nuevo.");
    }

    public async Task DisableLinkAsync(Guid ownerId, Guid propuestaId)
    {
        await GetOwnedAsync(ownerId, propuestaId);
        await SetTokenAsync(propuestaId, null);
    }

    public async Task<PropuestaCompartidaDto> GetSharedAsync(string token, Guid? viewerId)
    {
        var propuesta = await _context.Propuestas
            .AsNoTracking()
            .Include(p => p.User)
            .Include(p => p.Items).ThenInclude(i => i.Service)
            .Include(p => p.Colaboradores.Where(c => c.UserId == viewerId))
            .FirstOrDefaultAsync(p => p.ShareToken == token)
            ?? throw LinkNoDisponible();

        var acceso = propuesta.UserId == viewerId
            ? Dueno
            : propuesta.Colaboradores.FirstOrDefault()?.Estado.ToString();
        var esMiembro = acceso == Dueno || acceso == nameof(EstadoColaborador.Aceptado);

        return new PropuestaCompartidaDto
        {
            Nombre = propuesta.Nombre,
            DuenoNombre = propuesta.User?.Nombre ?? string.Empty,
            Salon = MapToItemDto(propuesta.Items.Single(i => i.EsSalon)),
            Servicios = propuesta.Items.Where(i => !i.EsSalon).OrderBy(i => i.FechaAgregado).ThenBy(i => i.Id).Select(MapToItemDto).ToList(),
            TotalEstimado = propuesta.Items.Sum(i => i.Service!.PrecioMinimo),
            MiAcceso = acceso,
            PropuestaId = esMiembro ? propuesta.Id : null
        };
    }

    public async Task<string> RequestAccessAsync(string token, Guid userId)
    {
        var propuesta = await _context.Propuestas.AsNoTracking().FirstOrDefaultAsync(p => p.ShareToken == token)
            ?? throw LinkNoDisponible();

        if (propuesta.UserId == userId)
            return Dueno;

        var existente = await FindEstadoAsync(propuesta.Id, userId);
        if (existente != null)
            return existente;

        _context.PropuestaColaboradores.Add(new PropuestaColaborador { PropuestaId = propuesta.Id, UserId = userId });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Otro pedido del mismo usuario llegó a la vez: vale el que quedó guardado.
            return await FindEstadoAsync(propuesta.Id, userId) ?? nameof(EstadoColaborador.Pendiente);
        }

        return nameof(EstadoColaborador.Pendiente);
    }

    public async Task ResolveRequestAsync(Guid ownerId, Guid propuestaId, Guid userId, bool aceptar)
    {
        var colaborador = await GetCollaboratorAsync(ownerId, propuestaId, userId);
        colaborador.Estado = aceptar ? EstadoColaborador.Aceptado : EstadoColaborador.Rechazado;
        await _context.SaveChangesAsync();
    }

    public async Task RemoveCollaboratorAsync(Guid ownerId, Guid propuestaId, Guid userId)
    {
        _context.PropuestaColaboradores.Remove(await GetCollaboratorAsync(ownerId, propuestaId, userId));
        await _context.SaveChangesAsync();
    }

    private async Task<Propuesta> GetOwnedAsync(Guid ownerId, Guid propuestaId)
    {
        var propuesta = await _context.Propuestas.AsNoTracking().FirstOrDefaultAsync(p => p.Id == propuestaId)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");

        return propuesta.UserId == ownerId
            ? propuesta
            : throw new UnauthorizedAccessException("Solo el dueño puede administrar el acceso a la propuesta.");
    }

    private async Task<PropuestaColaborador> GetCollaboratorAsync(Guid ownerId, Guid propuestaId, Guid userId)
    {
        await GetOwnedAsync(ownerId, propuestaId);
        return await _context.PropuestaColaboradores.FindAsync(propuestaId, userId)
            ?? throw new KeyNotFoundException("Esa persona no pidió acceso a la propuesta.");
    }

    // Directo a la base: el link no participa del control de versión de la edición.
    private Task<int> SetTokenAsync(Guid propuestaId, string? token) => _context.Propuestas
        .Where(p => p.Id == propuestaId)
        .ExecuteUpdateAsync(s => s.SetProperty(p => p.ShareToken, token));

    private async Task<string?> FindEstadoAsync(Guid propuestaId, Guid userId)
    {
        var colaborador = await _context.PropuestaColaboradores.AsNoTracking()
            .FirstOrDefaultAsync(c => c.PropuestaId == propuestaId && c.UserId == userId);
        return colaborador?.Estado.ToString();
    }

    private static KeyNotFoundException LinkNoDisponible() => new("Este link ya no está disponible.");

    private static ItemCompartidoDto MapToItemDto(PropuestaItem item) => new()
    {
        Id = item.ServiceId,
        Nombre = item.Service!.Nombre,
        TipoServicio = item.Service.TipoServicio,
        PrecioMinimo = item.Service.PrecioMinimo,
        Activo = item.Service.Activo
    };
}

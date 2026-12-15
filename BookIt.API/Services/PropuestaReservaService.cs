using System.Globalization;
using BookIt.API.Data;
using BookIt.API.DTOs;
using BookIt.API.Infrastructure;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookIt.API.Services;

public class PropuestaReservaService : IPropuestaReservaService
{
    private const int MaxAlternativas = 3;
    private const string YaRespondioMessage = "El proveedor ya respondió esta solicitud. Recargá la propuesta.";
    private readonly ApplicationDbContext _context;
    private readonly IDisponibilidadService _disponibilidad;
    private readonly IPropuestaService _propuestaService;

    public PropuestaReservaService(
        ApplicationDbContext context,
        IDisponibilidadService disponibilidad,
        IPropuestaService propuestaService)
    {
        _context = context;
        _disponibilidad = disponibilidad;
        _propuestaService = propuestaService;
    }

    private record Pedido(PropuestaItem Item, DateTime Slot, decimal PrecioVisto);

    public async Task<VerificacionDto> VerificarAsync(Guid ownerId, Guid propuestaId, ReservarPropuestaDto dto)
    {
        var (propuesta, pedidos) = await LoadPedidosAsync(ownerId, propuestaId, dto);
        var incluidos = propuesta.Items.Select(i => i.ServiceId).ToHashSet();
        var items = new List<VerificacionItemDto>();

        foreach (var (item, slot, _) in pedidos)
        {
            var service = item.Service!;
            var motivo = await _disponibilidad.GetMotivoNoDisponibleAsync(service, slot);
            items.Add(new VerificacionItemDto
            {
                ItemId = item.Id,
                ServiceId = item.ServiceId,
                Nombre = service.Nombre,
                EsSalon = item.EsSalon,
                Hora = HorarioUruguay.ToHoraLocal(slot),
                Disponible = motivo == null,
                Motivo = motivo,
                PrecioAnterior = item.PrecioReferencia,
                PrecioActual = service.PrecioMinimo,
                Alternativas = motivo == null ? new() : await GetAlternativasAsync(item, slot, incluidos)
            });
        }

        return new VerificacionDto
        {
            Items = items,
            TotalAnterior = items.All(i => i.PrecioAnterior != null) ? items.Sum(i => i.PrecioAnterior) : null,
            TotalActual = items.Sum(i => i.PrecioActual),
            PuedeReservar = items.All(i => i.Disponible)
        };
    }

    public async Task<PropuestaDto> ReservarAsync(Guid ownerId, Guid propuestaId, ReservarPropuestaDto dto)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        // Primero el bloqueo y después la lectura: lo que se verifica ya no puede cambiar hasta guardar.
        var bloqueados = await _context.PropuestaItems
            .Where(i => i.PropuestaId == propuestaId)
            .Select(i => i.ServiceId)
            .ToListAsync();
        await _disponibilidad.LockServicesAsync(bloqueados);

        var (propuesta, pedidos) = await LoadPedidosAsync(ownerId, propuestaId, dto);
        if (pedidos.Any(p => !bloqueados.Contains(p.Item.ServiceId)))
            throw new InvalidOperationException(PropuestaService.ConflictoMessage);

        foreach (var (item, slot, precioVisto) in pedidos)
        {
            var service = item.Service!;
            if (await _disponibilidad.GetMotivoNoDisponibleAsync(service, slot) is { } motivo)
                throw new InvalidOperationException($"{service.Nombre}: {motivo}");

            if (service.PrecioMinimo != precioVisto)
                throw new InvalidOperationException($"El precio de {service.Nombre} cambió. Revisá el presupuesto antes de enviar.");

            var reserva = new Reserva { ServiceId = item.ServiceId, UserId = ownerId, FechaReservaCliente = slot };
            _context.Reservas.Add(reserva);
            item.Reserva = reserva;
            item.PrecioReferencia = service.PrecioMinimo;
        }

        propuesta.FechaEvento = dto.Fecha;
        propuesta.Version++;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await _propuestaService.GetByIdAsync(ownerId, propuestaId);
    }

    public async Task<PropuestaDto> CancelarSolicitudAsync(Guid ownerId, Guid propuestaId, Guid itemId, int version)
    {
        var propuesta = await LoadOwnedAsync(_context.Propuestas.AsNoTracking(), ownerId, propuestaId, version);
        var item = propuesta.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new KeyNotFoundException("El elemento no está en la propuesta.");

        switch (item.GetEstado())
        {
            case EstadoItem.Aceptado:
                throw new InvalidOperationException("El proveedor ya aceptó esta reserva. Para cancelarla, contactalo directamente.");
            case EstadoItem.Rechazado:
                throw new InvalidOperationException(YaRespondioMessage);
            case not EstadoItem.Solicitado:
                throw new ArgumentException("Este elemento no tiene una solicitud pendiente.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        await _disponibilidad.LockServicesAsync([item.ServiceId]);

        var canceladas = await _context.Reservas.Where(r => r.Id == item.ReservaId && !r.Confirmada).ExecuteDeleteAsync();
        if (canceladas == 0)
            throw new InvalidOperationException(YaRespondioMessage);

        var actualizadas = await _context.Propuestas
            .Where(p => p.Id == propuestaId && p.Version == version)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Version, version + 1));
        if (actualizadas == 0)
            throw new InvalidOperationException(PropuestaService.ConflictoMessage);

        await transaction.CommitAsync();
        return await _propuestaService.GetByIdAsync(ownerId, propuestaId);
    }

    /// <summary>Carga la propuesta y valida que el pedido cubra todo lo que falta reservar.</summary>
    private async Task<(Propuesta, List<Pedido>)> LoadPedidosAsync(Guid ownerId, Guid propuestaId, ReservarPropuestaDto dto)
    {
        var propuesta = await LoadOwnedAsync(_context.Propuestas, ownerId, propuestaId, dto.Version);

        if (propuesta.Items.Any(i => i.GetEstado() == EstadoItem.Rechazado))
            throw new ArgumentException("Reemplazá o quitá los elementos rechazados para continuar.");

        var pendientes = propuesta.Items.Where(i => i.GetEstado() == EstadoItem.SinReservar)
            .OrderByDescending(i => i.EsSalon).ThenBy(i => i.FechaAgregado).ThenBy(i => i.Id).ToList();
        if (pendientes.Count == 0)
            throw new ArgumentException("No hay elementos por reservar.");

        if (dto.Items.Count != pendientes.Count || !pendientes.Select(i => i.Id).ToHashSet().SetEquals(dto.Items.Select(i => i.ItemId)))
            throw new ArgumentException("El pedido tiene que incluir todos los elementos sin reservar, una sola vez.");

        if (propuesta.TieneFechaFija() && dto.Fecha != propuesta.FechaEvento)
            throw new ArgumentException("Ya hay elementos solicitados o aceptados, así que la fecha del evento no se puede cambiar.");

        var horarios = dto.Items.ToDictionary(i => i.ItemId);
        return (propuesta, pendientes
            .Select(i => new Pedido(i, HorarioUruguay.ToUtcSlot(dto.Fecha, TimeOnly.ParseExact(horarios[i.Id].Hora, "HH:mm", CultureInfo.InvariantCulture)), horarios[i.Id].PrecioVisto))
            .ToList());
    }

    private static async Task<Propuesta> LoadOwnedAsync(IQueryable<Propuesta> query, Guid ownerId, Guid propuestaId, int version)
    {
        var propuesta = await query
            .Include(p => p.Items).ThenInclude(i => i.Service).ThenInclude(s => s!.DireccionCompleta)
            .Include(p => p.Items).ThenInclude(i => i.Reserva)
            .FirstOrDefaultAsync(p => p.Id == propuestaId)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");

        if (propuesta.UserId != ownerId)
            throw new UnauthorizedAccessException("Solo el dueño puede reservar la propuesta.");

        if (propuesta.Version != version)
            throw new InvalidOperationException(PropuestaService.ConflictoMessage);

        return propuesta;
    }

    private async Task<List<AlternativaDto>> GetAlternativasAsync(PropuestaItem item, DateTime slot, HashSet<Guid> excluidos)
    {
        var original = item.Service!;
        var departamentoId = original.DireccionCompleta?.DepartamentoId;

        var activos = await _context.Services.AsNoTracking()
            .Include(s => s.DireccionCompleta)
            .Where(s => s.Activo && !excluidos.Contains(s.Id))
            .ToListAsync();
        var candidatos = activos
            .Where(s => item.EsSalon
                ? PropuestaService.IsSalonTipo(s.TipoServicio)
                : string.Equals(s.TipoServicio, original.TipoServicio, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(s => item.EsSalon && departamentoId != null && s.DireccionCompleta?.DepartamentoId == departamentoId)
            .ThenBy(s => Math.Abs(s.PrecioMinimo - original.PrecioMinimo))
            .ThenBy(s => s.Nombre);

        var alternativas = new List<AlternativaDto>();
        foreach (var candidato in candidatos)
        {
            if (await _disponibilidad.GetMotivoNoDisponibleAsync(candidato, slot) != null)
                continue;

            alternativas.Add(new AlternativaDto
            {
                ServiceId = candidato.Id,
                Nombre = candidato.Nombre,
                PrecioMinimo = candidato.PrecioMinimo
            });
            if (alternativas.Count == MaxAlternativas)
                break;
        }

        return alternativas;
    }
}

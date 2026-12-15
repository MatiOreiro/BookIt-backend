using System.Text.Json;
using BookIt.API.Data;
using BookIt.API.Infrastructure;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookIt.API.Services;

public class DisponibilidadService : IDisponibilidadService
{
    // Los mismos valores por defecto que usa el calendario del frontend.
    private const int AperturaPorDefecto = 8;
    private const int CierrePorDefecto = 22;
    private readonly ApplicationDbContext _context;

    public DisponibilidadService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task EnsureSlotLibreAsync(Guid serviceId, DateTime slotUtc, Guid? excludeVisitaId = null)
    {
        if (await GetChoqueAsync(serviceId, slotUtc, excludeVisitaId) is { } motivo)
            throw new ArgumentException(motivo);
    }

    public async Task<string?> GetMotivoNoDisponibleAsync(Service service, DateTime slotUtc)
    {
        if (!service.Activo)
            return "Ya no está disponible.";

        if (slotUtc <= DateTime.UtcNow)
            return "El horario ya pasó.";

        var local = HorarioUruguay.ToLocal(slotUtc);
        if (ParseDias(service.DiasAtencionJson) is { Count: > 0 } dias && !dias.Contains((int)local.DayOfWeek))
            return "No atiende ese día.";

        var apertura = service.HoraAperturaReserva ?? AperturaPorDefecto;
        var cierre = service.HoraCierreReserva ?? CierrePorDefecto;
        if (local.Hour < apertura || local.Hour >= cierre)
            return $"Atiende de {apertura:00}:00 a {cierre:00}:00.";

        return await GetChoqueAsync(service.Id, slotUtc, excludeVisitaId: null);
    }

    public async Task LockServicesAsync(IEnumerable<Guid> serviceIds)
    {
        // Siempre en el mismo orden, para que dos pedidos no se esperen mutuamente.
        foreach (var id in serviceIds.Distinct().Order())
            await _context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))");
    }

    // Las reservas sin HorasReservadas bloquean solo su bloque inicial de 30 minutos.
    private async Task<string?> GetChoqueAsync(Guid serviceId, DateTime slot, Guid? excludeVisitaId)
    {
        var hasVisita = await _context.Visitas.AnyAsync(v =>
            v.ServiceId == serviceId &&
            v.FechaHoraSolicitada == slot &&
            (v.Estado == "Pendiente" || v.Estado == "Confirmada") &&
            (excludeVisitaId == null || v.Id != excludeVisitaId));

        if (hasVisita)
            return "Ya existe una visita o reserva para ese horario.";

        var hasUnconfirmedReserva = await _context.Reservas.AnyAsync(r =>
            r.ServiceId == serviceId &&
            r.FechaReservaCliente == slot &&
            !r.Confirmada);

        if (hasUnconfirmedReserva)
            return "Ya existe una reserva pendiente para ese horario.";

        var confirmedReservas = await _context.Reservas
            .Where(r => r.ServiceId == serviceId && r.Confirmada)
            .Select(r => new { r.FechaReservaCliente, r.HorasReservadas })
            .ToListAsync();

        var overlaps = confirmedReservas.Any(r =>
        {
            var end = r.HorasReservadas.HasValue
                ? r.FechaReservaCliente.AddHours((double)r.HorasReservadas.Value)
                : r.FechaReservaCliente.AddMinutes(30);
            return slot >= r.FechaReservaCliente && slot < end;
        });

        return overlaps ? "El horario solicitado se solapa con una reserva confirmada." : null;
    }

    private static List<int>? ParseDias(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<List<int>>(json); }
        catch (JsonException) { return null; }
    }
}

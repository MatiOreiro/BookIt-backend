using BookIt.API.Models;

namespace BookIt.API.Services.Interfaces;

public interface IDisponibilidadService
{
    /// <summary>Falla si el horario choca con una visita, una solicitud pendiente o una reserva confirmada.</summary>
    Task EnsureSlotLibreAsync(Guid serviceId, DateTime slotUtc, Guid? excludeVisitaId = null);

    /// <summary>Motivo por el que no se puede reservar, o null si está disponible.</summary>
    Task<string?> GetMotivoNoDisponibleAsync(Service service, DateTime slotUtc);

    /// <summary>
    /// Hace que los pedidos sobre los mismos servicios (o invitaciones) se resuelvan de a uno hasta terminar
    /// la transacción, que ya debe estar abierta. Hay que llamarlo antes de leer lo que se va a verificar.
    /// </summary>
    Task LockAsync(IEnumerable<Guid> ids);
}

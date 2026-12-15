using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

/// <summary>Reserva de una propuesta completa. Todas las operaciones son solo para el dueño.</summary>
public interface IPropuestaReservaService
{
    /// <summary>Informa disponibilidad, precios y alternativas sin reservar nada.</summary>
    Task<VerificacionDto> VerificarAsync(Guid ownerId, Guid propuestaId, ReservarPropuestaDto dto);

    /// <summary>Envía una solicitud por cada elemento sin reservar, o ninguna si algo cambió.</summary>
    Task<PropuestaDto> ReservarAsync(Guid ownerId, Guid propuestaId, ReservarPropuestaDto dto);

    Task<PropuestaDto> CancelarSolicitudAsync(Guid ownerId, Guid propuestaId, Guid itemId, int version);
}

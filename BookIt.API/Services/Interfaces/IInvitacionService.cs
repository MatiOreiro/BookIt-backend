using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

/// <summary>Invitación y lista de invitados, para el dueño de la propuesta.</summary>
public interface IInvitacionService
{
    Task<PanelInvitacionDto> GetPanelAsync(Guid ownerId, Guid propuestaId);
    Task<PanelInvitacionDto> GetOrCreateAsync(Guid ownerId, Guid propuestaId, bool renovar);
    Task<PanelInvitacionDto> SetAbiertaAsync(Guid ownerId, Guid propuestaId, bool abierta);
    Task RemoveRespuestaAsync(Guid ownerId, Guid propuestaId, Guid respuestaId);
}

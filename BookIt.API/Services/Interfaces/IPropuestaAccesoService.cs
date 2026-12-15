using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

public interface IPropuestaAccesoService
{
    Task<string> GetOrCreateLinkAsync(Guid ownerId, Guid propuestaId, bool renovar);
    Task DisableLinkAsync(Guid ownerId, Guid propuestaId);
    Task<PropuestaCompartidaDto> GetSharedAsync(string token, Guid? viewerId);

    /// <summary>Registra el pedido si no existe y devuelve el acceso actual del usuario.</summary>
    Task<string> RequestAccessAsync(string token, Guid userId);
    Task ResolveRequestAsync(Guid ownerId, Guid propuestaId, Guid userId, bool aceptar);
    Task RemoveCollaboratorAsync(Guid ownerId, Guid propuestaId, Guid userId);
}

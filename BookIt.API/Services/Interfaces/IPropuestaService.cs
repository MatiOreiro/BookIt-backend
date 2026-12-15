using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

public interface IPropuestaService
{
    Task<PropuestaDto> CreateAsync(Guid currentUserId, CreatePropuestaDto dto);
    Task<IEnumerable<PropuestaDto>> GetByUserIdAsync(Guid userId);
    Task<PropuestaDto> GetByIdAsync(Guid currentUserId, Guid propuestaId);
    Task<PropuestaDto> RenameAsync(Guid currentUserId, Guid propuestaId, RenamePropuestaDto dto);
    Task<PropuestaDto> AddItemAsync(Guid currentUserId, Guid propuestaId, PropuestaItemInputDto dto);
    Task<PropuestaDto> ReplaceItemAsync(Guid currentUserId, Guid propuestaId, Guid itemId, PropuestaItemInputDto dto);
    Task<PropuestaDto> RemoveItemAsync(Guid currentUserId, Guid propuestaId, Guid itemId, int version);
    Task DeleteAsync(Guid currentUserId, Guid propuestaId);
}

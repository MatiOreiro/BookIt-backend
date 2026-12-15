using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

public interface IPropuestaService
{
    Task<PropuestaDto> CreateAsync(Guid currentUserId, CreatePropuestaDto dto);
    Task<IEnumerable<PropuestaDto>> GetByUserIdAsync(Guid userId);
    Task<PropuestaDto> GetByIdAsync(Guid currentUserId, Guid propuestaId);
    Task DeleteAsync(Guid currentUserId, Guid propuestaId);
}

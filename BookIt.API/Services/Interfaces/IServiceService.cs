using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

public interface IServiceService
{
    Task<IEnumerable<ServiceDto>> GetAllAsync(Guid? viewerId = null, bool isAdmin = false);
    Task<IEnumerable<ServiceDto>> GetActiveAsync(Guid? viewerId = null, bool isAdmin = false);
    Task<ServiceDto?> GetByIdAsync(Guid id, Guid? viewerId = null, bool isAdmin = false);
    Task<IEnumerable<ServiceDto>> GetByVendorIdAsync(Guid vendorId, Guid? viewerId = null, bool isAdmin = false);
    Task<ServiceDto> CreateAsync(Guid currentUserId, CreateServiceDto dto);
    Task<ServiceDto> UpdateAsync(Guid serviceId, Guid currentUserId, bool isAdmin, CreateServiceDto dto);
    Task DeleteAsync(Guid serviceId, Guid currentUserId, bool isAdmin);
    Task<IEnumerable<ServiceDto>> SearchAsync(string? searchTerm, string? location, decimal? minPrice, decimal? maxPrice, Guid? viewerId = null, bool isAdmin = false);
    Task<IEnumerable<ServiceDto>> FilterByPriceAndTypeAsync(decimal? minPrice, decimal? maxPrice, string? tipoServicio, List<Guid>? categoryIds, Guid? viewerId = null, bool isAdmin = false);
    Task<IEnumerable<ServicioAsociadoDto>> GetServiciosAsociadosAsync(Guid salonId);
    Task<ServicioAsociadoDto> AsociarServicioAsync(Guid salonId, Guid serviceId, Guid currentUserId);
    Task QuitarServicioAsociadoAsync(Guid salonId, Guid serviceId, Guid currentUserId);
}

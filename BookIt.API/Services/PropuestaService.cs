using BookIt.API.Data;
using BookIt.API.DTOs;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BookIt.API.Services;

public class PropuestaService : IPropuestaService
{
    private readonly ApplicationDbContext _context;

    public PropuestaService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<PropuestaDto> CreateAsync(Guid currentUserId, CreatePropuestaDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Nombre))
            throw new ArgumentException("El nombre de la propuesta es obligatorio.");

        if (dto.ServiceIds == null || dto.ServiceIds.Count == 0)
            throw new ArgumentException("La propuesta debe incluir al menos un servicio.");

        if (dto.ServiceIds.Distinct().Count() != dto.ServiceIds.Count)
            throw new ArgumentException("No se puede repetir el mismo servicio en la propuesta.");

        if (dto.ServiceIds.Contains(dto.SalonId))
            throw new ArgumentException("El salón no puede figurar también como servicio.");

        var salon = await _context.Services
            .Include(s => s.Vendor)
            .FirstOrDefaultAsync(s => s.Id == dto.SalonId)
            ?? throw new KeyNotFoundException("Salón no encontrado.");

        if (!IsSalonTipo(salon.TipoServicio))
            throw new ArgumentException("El servicio indicado como salón no es un salón.");

        if (!salon.Activo)
            throw new ArgumentException("El salón indicado no está activo.");

        var servicios = await _context.Services
            .Include(s => s.Vendor)
            .Where(s => dto.ServiceIds.Contains(s.Id))
            .ToListAsync();

        if (servicios.Count != dto.ServiceIds.Count)
            throw new KeyNotFoundException("Alguno de los servicios indicados no existe.");

        if (servicios.Any(s => IsSalonTipo(s.TipoServicio)))
            throw new ArgumentException("Los servicios de la propuesta no pueden ser salones.");

        if (servicios.Any(s => !s.Activo))
            throw new ArgumentException("Todos los servicios deben estar activos.");

        var propuesta = new Propuesta
        {
            UserId = currentUserId,
            Nombre = dto.Nombre.Trim()
        };

        // Un microsegundo de diferencia conserva el orden en que se eligieron los servicios.
        propuesta.Items.Add(NewItem(salon, esSalon: true, propuesta.FechaCreacion));
        foreach (var (serviceId, index) in dto.ServiceIds.Select((id, index) => (id, index)))
            propuesta.Items.Add(NewItem(servicios.First(s => s.Id == serviceId), esSalon: false,
                propuesta.FechaCreacion.AddMicroseconds(index + 1)));

        _context.Propuestas.Add(propuesta);
        await _context.SaveChangesAsync();

        return await GetByIdAsync(currentUserId, propuesta.Id);
    }

    public async Task<IEnumerable<PropuestaDto>> GetByUserIdAsync(Guid userId)
    {
        var propuestas = await PropuestasConDetalle()
            .Where(p => p.UserId == userId
                || p.Colaboradores.Any(c => c.UserId == userId && c.Estado == EstadoColaborador.Aceptado))
            .OrderByDescending(p => p.FechaCreacion)
            .ToListAsync();

        return propuestas.Select(p => MapToDto(p, userId));
    }

    public async Task<PropuestaDto> GetByIdAsync(Guid currentUserId, Guid propuestaId) =>
        MapToDto(await GetForMemberAsync(currentUserId, propuestaId), currentUserId);

    public async Task DeleteAsync(Guid currentUserId, Guid propuestaId)
    {
        var propuesta = await _context.Propuestas.FirstOrDefaultAsync(p => p.Id == propuestaId)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");

        if (propuesta.UserId != currentUserId)
            throw new UnauthorizedAccessException("No tenés permiso para eliminar esta propuesta.");

        _context.Propuestas.Remove(propuesta);
        await _context.SaveChangesAsync();
    }

    /// <summary>Carga la propuesta si el usuario es el dueño o un colaborador aceptado.</summary>
    private async Task<Propuesta> GetForMemberAsync(Guid userId, Guid propuestaId)
    {
        var propuesta = await PropuestasConDetalle().FirstOrDefaultAsync(p => p.Id == propuestaId)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");

        var esMiembro = propuesta.UserId == userId
            || propuesta.Colaboradores.Any(c => c.UserId == userId && c.Estado == EstadoColaborador.Aceptado);

        return esMiembro
            ? propuesta
            : throw new UnauthorizedAccessException("No tenés acceso a esta propuesta.");
    }

    private IQueryable<Propuesta> PropuestasConDetalle() => _context.Propuestas
        .Include(p => p.User)
        .Include(p => p.Items).ThenInclude(i => i.Service).ThenInclude(s => s!.Vendor)
        .Include(p => p.Colaboradores).ThenInclude(c => c.User)
        .AsSplitQuery();

    private static PropuestaItem NewItem(Service service, bool esSalon, DateTime fecha) => new()
    {
        ServiceId = service.Id,
        EsSalon = esSalon,
        PrecioReferencia = service.PrecioMinimo,
        FechaAgregado = fecha
    };

    private static PropuestaDto MapToDto(Propuesta propuesta, Guid viewerId)
    {
        var esDueno = propuesta.UserId == viewerId;

        return new PropuestaDto
        {
            Id = propuesta.Id,
            Nombre = propuesta.Nombre,
            FechaCreacion = propuesta.FechaCreacion,
            Version = propuesta.Version,
            Rol = esDueno ? "dueño" : "colaborador",
            DuenoNombre = propuesta.User?.Nombre ?? string.Empty,
            Salon = MapToItemDto(propuesta.Items.Single(i => i.EsSalon)),
            Servicios = propuesta.Items.Where(i => !i.EsSalon).OrderBy(i => i.FechaAgregado).Select(MapToItemDto).ToList(),
            TotalEstimado = propuesta.Items.Sum(i => i.Service!.PrecioMinimo),
            ShareToken = esDueno ? propuesta.ShareToken : null,
            SolicitudesPendientes = esDueno ? propuesta.Colaboradores.Count(c => c.Estado == EstadoColaborador.Pendiente) : 0,
            Colaboradores = esDueno
                ? propuesta.Colaboradores.OrderBy(c => c.FechaSolicitud).Select(c => new ColaboradorDto
                {
                    UserId = c.UserId,
                    Nombre = c.User?.Nombre ?? string.Empty,
                    Email = c.User?.Email ?? string.Empty,
                    Estado = c.Estado.ToString()
                }).ToList()
                : new()
        };
    }

    private static PropuestaItemDto MapToItemDto(PropuestaItem item) => new()
    {
        ItemId = item.Id,
        Id = item.ServiceId,
        Nombre = item.Service!.Nombre,
        TipoServicio = item.Service.TipoServicio,
        PrecioMinimo = item.Service.PrecioMinimo,
        PrecioReferencia = item.PrecioReferencia,
        Activo = item.Service.Activo,
        VendorNombre = item.Service.Vendor?.Nombre,
        VendorEmail = item.Service.Vendor?.Email,
        VendorTelefono = item.Service.Vendor?.Telefono
    };

    private static bool IsSalonTipo(string tipoServicio) =>
        string.Equals(tipoServicio, "Salón", StringComparison.OrdinalIgnoreCase)
        || string.Equals(tipoServicio, "Salon", StringComparison.OrdinalIgnoreCase);
}

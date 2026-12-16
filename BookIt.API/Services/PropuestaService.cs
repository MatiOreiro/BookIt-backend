using BookIt.API.Data;
using BookIt.API.DTOs;
using BookIt.API.Infrastructure;
using BookIt.API.Models;
using BookIt.API.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BookIt.API.Services;

public class PropuestaService : IPropuestaService
{
    internal const string ConflictoMessage = "Otra persona modificó la propuesta. Recargala para ver los cambios.";
    private readonly ApplicationDbContext _context;
    private readonly IDisponibilidadService _disponibilidad;

    public PropuestaService(ApplicationDbContext context, IDisponibilidadService disponibilidad)
    {
        _context = context;
        _disponibilidad = disponibilidad;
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

    public Task<PropuestaDto> RenameAsync(Guid currentUserId, Guid propuestaId, RenamePropuestaDto dto) =>
        EditAsync(currentUserId, propuestaId, dto.Version, propuesta =>
        {
            propuesta.Nombre = dto.Nombre.Trim();
            return Task.CompletedTask;
        });

    public Task<PropuestaDto> AddItemAsync(Guid currentUserId, Guid propuestaId, PropuestaItemInputDto dto) =>
        EditAsync(currentUserId, propuestaId, dto.Version, async propuesta =>
        {
            var service = await GetSelectableServiceAsync(propuesta, dto.ServiceId, debeSerSalon: false);
            propuesta.Items.Add(NewItem(service, esSalon: false, DateTime.UtcNow));
        });

    public Task<PropuestaDto> ReplaceItemAsync(Guid currentUserId, Guid propuestaId, Guid itemId, PropuestaItemInputDto dto) =>
        EditAsync(currentUserId, propuestaId, dto.Version, async propuesta =>
        {
            var item = GetItem(propuesta, itemId);
            EnsureEditable(item);
            var service = await GetSelectableServiceAsync(propuesta, dto.ServiceId, debeSerSalon: item.EsSalon);
            item.Service = service;
            item.ServiceId = service.Id;
            item.PrecioReferencia = service.PrecioMinimo;
            item.FechaRechazo = null;
        });

    public Task<PropuestaDto> RemoveItemAsync(Guid currentUserId, Guid propuestaId, Guid itemId, int version) =>
        EditAsync(currentUserId, propuestaId, version, propuesta =>
        {
            var item = GetItem(propuesta, itemId);
            if (item.EsSalon)
                throw new ArgumentException("El salón no se puede quitar. Podés reemplazarlo por otro.");

            EnsureEditable(item);
            propuesta.Items.Remove(item);
            return Task.CompletedTask;
        });

    public async Task DeleteAsync(Guid currentUserId, Guid propuestaId)
    {
        var propuesta = await _context.Propuestas.AsNoTracking()
            .Include(p => p.Items).ThenInclude(i => i.Reserva)
            .FirstOrDefaultAsync(p => p.Id == propuestaId)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");

        if (propuesta.UserId != currentUserId)
            throw new UnauthorizedAccessException("No tenés permiso para eliminar esta propuesta.");

        if (propuesta.Items.Any(i => i.GetEstado() == EstadoItem.Aceptado))
            throw new ArgumentException("No se puede eliminar una propuesta con reservas aceptadas.");

        var reservaIds = propuesta.Items.Where(i => i.ReservaId != null).Select(i => i.ReservaId!.Value).ToList();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        await _disponibilidad.LockAsync(propuesta.Items.Where(i => i.ReservaId != null).Select(i => i.ServiceId));

        // Las condiciones cubren que un proveedor acepte o alguien edite mientras se elimina.
        await _context.Reservas.Where(r => reservaIds.Contains(r.Id) && !r.Confirmada).ExecuteDeleteAsync();
        var quedanReservas = await _context.Reservas.AnyAsync(r => reservaIds.Contains(r.Id));
        var eliminadas = quedanReservas ? 0 : await _context.Propuestas
            .Where(p => p.Id == propuestaId && p.Version == propuesta.Version)
            .ExecuteDeleteAsync();
        if (eliminadas == 0)
            throw new InvalidOperationException(ConflictoMessage);

        await transaction.CommitAsync();
    }

    private static void EnsureEditable(PropuestaItem item)
    {
        switch (item.GetEstado())
        {
            case EstadoItem.Solicitado:
                throw new ArgumentException("Cancelá la solicitud antes de cambiar este elemento.");
            case EstadoItem.Aceptado:
                throw new ArgumentException("Este elemento ya está reservado y no se puede cambiar.");
        }
    }

    /// <summary>Aplica un cambio solo si parte de la última versión, y sube la versión en el mismo guardado.</summary>
    private async Task<PropuestaDto> EditAsync(Guid userId, Guid propuestaId, int version, Func<Propuesta, Task> change)
    {
        var propuesta = await GetForMemberAsync(userId, propuestaId);
        if (propuesta.Version != version)
            throw new InvalidOperationException(ConflictoMessage);

        await change(propuesta);
        propuesta.Version++;

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException
            || ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new InvalidOperationException(ConflictoMessage);
        }

        return MapToDto(propuesta, userId);
    }

    private static PropuestaItem GetItem(Propuesta propuesta, Guid itemId) =>
        propuesta.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new KeyNotFoundException("El elemento no está en la propuesta.");

    private async Task<Service> GetSelectableServiceAsync(Propuesta propuesta, Guid serviceId, bool debeSerSalon)
    {
        var service = await _context.Services
            .Include(s => s.Vendor)
            .FirstOrDefaultAsync(s => s.Id == serviceId)
            ?? throw new KeyNotFoundException("Servicio no encontrado.");

        if (IsSalonTipo(service.TipoServicio) != debeSerSalon)
            throw new ArgumentException(debeSerSalon
                ? "Solo podés reemplazar el salón por otro salón."
                : "La propuesta ya tiene un salón. Reemplazalo en lugar de agregar otro.");

        if (!service.Activo)
            throw new ArgumentException("El servicio indicado no está activo.");

        if (propuesta.Items.Any(i => i.ServiceId == serviceId))
            throw new ArgumentException("Ese servicio ya está en la propuesta.");

        return service;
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
        .Include(p => p.Invitacion)
        .Include(p => p.Items).ThenInclude(i => i.Service).ThenInclude(s => s!.Vendor)
        .Include(p => p.Items).ThenInclude(i => i.Reserva)
        .Include(p => p.Colaboradores).ThenInclude(c => c.User)
        .AsSplitQuery();

    private static PropuestaItem NewItem(Service service, bool esSalon, DateTime fecha) => new()
    {
        ServiceId = service.Id,
        Service = service,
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
            Estado = propuesta.GetEstado().ToString(),
            FechaEvento = propuesta.FechaEvento,
            FechaFija = propuesta.TieneFechaFija(),
            DuenoNombre = propuesta.User?.Nombre ?? string.Empty,
            Salon = MapToItemDto(propuesta.Items.Single(i => i.EsSalon)),
            Servicios = propuesta.Items.Where(i => !i.EsSalon).OrderBy(i => i.FechaAgregado).ThenBy(i => i.Id).Select(MapToItemDto).ToList(),
            TotalEstimado = propuesta.Items.Sum(i => MontoAceptado(i) ?? i.Service!.PrecioMinimo),
            ShareToken = esDueno ? propuesta.ShareToken : null,
            TieneInvitacion = esDueno && propuesta.Invitacion != null,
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

    private static decimal? MontoAceptado(PropuestaItem item) =>
        item.GetEstado() == EstadoItem.Aceptado ? item.Reserva!.MontoAcordado : null;

    private static PropuestaItemDto MapToItemDto(PropuestaItem item) => new()
    {
        ItemId = item.Id,
        Id = item.ServiceId,
        Nombre = item.Service!.Nombre,
        TipoServicio = item.Service.TipoServicio,
        PrecioMinimo = item.Service.PrecioMinimo,
        PrecioReferencia = item.PrecioReferencia,
        Activo = item.Service.Activo,
        Estado = item.GetEstado().ToString(),
        Hora = item.Reserva == null ? null : HorarioUruguay.ToHoraLocal(item.Reserva.FechaReservaCliente),
        MontoAcordado = MontoAceptado(item),
        VendorNombre = item.Service.Vendor?.Nombre,
        VendorEmail = item.Service.Vendor?.Email,
        VendorTelefono = item.Service.Vendor?.Telefono
    };

    internal static bool IsSalonTipo(string tipoServicio) =>
        string.Equals(tipoServicio, "Salón", StringComparison.OrdinalIgnoreCase)
        || string.Equals(tipoServicio, "Salon", StringComparison.OrdinalIgnoreCase);
}

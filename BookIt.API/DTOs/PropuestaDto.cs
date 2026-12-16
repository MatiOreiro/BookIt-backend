namespace BookIt.API.DTOs;

public class PropuestaDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; }
    public int Version { get; set; }

    /// <summary>"dueño" o "colaborador", según quién consulta.</summary>
    public string Rol { get; set; } = string.Empty;
    /// <summary>"Borrador", "Solicitada" o "Confirmada".</summary>
    public string Estado { get; set; } = string.Empty;
    public DateOnly? FechaEvento { get; set; }

    /// <summary>Hay algo solicitado o aceptado, así que la fecha no se puede cambiar.</summary>
    public bool FechaFija { get; set; }
    public string DuenoNombre { get; set; } = string.Empty;
    public PropuestaItemDto Salon { get; set; } = new();
    public List<PropuestaItemDto> Servicios { get; set; } = new();
    public decimal TotalEstimado { get; set; }

    // Solo para el dueño
    public string? ShareToken { get; set; }
    public bool TieneInvitacion { get; set; }
    public int SolicitudesPendientes { get; set; }
    public List<ColaboradorDto> Colaboradores { get; set; } = new();
}

public class ColaboradorDto
{
    public Guid UserId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
}

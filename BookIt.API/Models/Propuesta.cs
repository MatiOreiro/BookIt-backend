namespace BookIt.API.Models;

public class Propuesta
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    /// <summary>Código del link público. Null = link desactivado.</summary>
    public string? ShareToken { get; set; }

    /// <summary>Sube con cada edición; detecta cambios simultáneos.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Día del evento en Uruguay, elegido al reservar.</summary>
    public DateOnly? FechaEvento { get; set; }

    public User? User { get; set; }
    public Invitacion? Invitacion { get; set; }
    public ICollection<PropuestaItem> Items { get; set; } = new List<PropuestaItem>();
    public ICollection<PropuestaColaborador> Colaboradores { get; set; } = new List<PropuestaColaborador>();
}

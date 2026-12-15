namespace BookIt.API.Models;

public class PropuestaItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PropuestaId { get; set; }
    public Guid ServiceId { get; set; }
    public bool EsSalon { get; set; }

    /// <summary>Precio mínimo al agregar el elemento. Null en propuestas anteriores a este dato.</summary>
    public decimal? PrecioReferencia { get; set; }
    public DateTime FechaAgregado { get; set; } = DateTime.UtcNow;

    /// <summary>Solicitud enviada al proveedor. Vuelve a null si se cancela o se rechaza.</summary>
    public Guid? ReservaId { get; set; }

    /// <summary>Distingue un elemento rechazado de uno que nunca se solicitó.</summary>
    public DateTime? FechaRechazo { get; set; }

    public Reserva? Reserva { get; set; }
    public Propuesta? Propuesta { get; set; }
    public Service? Service { get; set; }
}

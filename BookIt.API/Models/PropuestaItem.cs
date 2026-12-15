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

    public Propuesta? Propuesta { get; set; }
    public Service? Service { get; set; }
}

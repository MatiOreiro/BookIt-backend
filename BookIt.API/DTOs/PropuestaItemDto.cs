namespace BookIt.API.DTOs;

public class PropuestaItemDto
{
    /// <summary>Id del elemento dentro de la propuesta.</summary>
    public Guid ItemId { get; set; }

    /// <summary>Id del servicio o salón.</summary>
    public Guid Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string TipoServicio { get; set; } = string.Empty;
    public decimal PrecioMinimo { get; set; }
    public decimal? PrecioReferencia { get; set; }
    public bool Activo { get; set; }

    /// <summary>"SinReservar", "Solicitado", "Aceptado" o "Rechazado".</summary>
    public string Estado { get; set; } = string.Empty;

    /// <summary>Hora de la reserva en Uruguay, como "20:00".</summary>
    public string? Hora { get; set; }
    public decimal? MontoAcordado { get; set; }
    public string? VendorNombre { get; set; }
    public string? VendorEmail { get; set; }
    public string? VendorTelefono { get; set; }
}

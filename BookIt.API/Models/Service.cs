namespace BookIt.API.Models;

public class Service
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid VendorId { get; set; } // FK to User (vendor)
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Ubicacion { get; set; } = string.Empty;
    public string TipoServicio { get; set; } = string.Empty;
    public decimal PrecioMinimo { get; set; }
    public decimal PrecioMaximo { get; set; }
    public Guid? DireccionId { get; set; }
    
    // Campos opcionales para salones
    public string? Direccion { get; set; }
    public string? ImageUrlsJson { get; set; }
    public int? Capacidad { get; set; }

    // Horarios y días de atención
    // DiasAtencionJson: JSON array de DayOfWeek (0=Dom, 1=Lun, ..., 6=Sáb). Null = todos los días.
    public string? DiasAtencionJson { get; set; }
    public int? HoraAperturaReserva { get; set; }
    public int? HoraCierreReserva { get; set; }
    public int? HoraAperturaVisita { get; set; }
    public int? HoraCierreVisita { get; set; }
    
    public bool Activo { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public User? Vendor { get; set; }
    public Direccion? DireccionCompleta { get; set; }
    public ICollection<ServiceEventCategory> ServiceEventCategories { get; set; } = new List<ServiceEventCategory>();
    public ICollection<ServiceTag> ServiceTags { get; set; } = new List<ServiceTag>();
    public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
    public ICollection<Visita> Visitas { get; set; } = new List<Visita>();
    public ICollection<SalonService> ServiciosAsociados { get; set; } = new List<SalonService>();
    public ICollection<SalonService> SalonesQueLoIncluyen { get; set; } = new List<SalonService>();
    public ICollection<Resena> Resenas { get; set; } = new List<Resena>();
}

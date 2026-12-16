namespace BookIt.API.Models;

public class InvitacionRespuesta
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvitacionId { get; set; }

    /// <summary>Lo genera el formulario; un reintento con el mismo valor no crea otra respuesta.</summary>
    public Guid EnvioId { get; set; }

    /// <summary>Código personal para ver y cambiar la respuesta.</summary>
    public string Codigo { get; set; } = string.Empty;
    public bool Asiste { get; set; }
    public DateTime FechaRespuesta { get; set; } = DateTime.UtcNow;
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

    public Invitacion? Invitacion { get; set; }
    public ICollection<InvitacionPersona> Personas { get; set; } = new List<InvitacionPersona>();
}

namespace BookIt.API.Models;

/// <summary>Invitación pública de un evento confirmado: un solo link para todos los invitados.</summary>
public class Invitacion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PropuestaId { get; set; }
    public string Token { get; set; } = string.Empty;
    public bool Abierta { get; set; } = true;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public Propuesta? Propuesta { get; set; }
    public ICollection<InvitacionApertura> Aperturas { get; set; } = new List<InvitacionApertura>();
    public ICollection<InvitacionRespuesta> Respuestas { get; set; } = new List<InvitacionRespuesta>();
}

namespace BookIt.API.Models;

/// <summary>Navegador que abrió la invitación. El identificador es aleatorio y no dice nada de la persona.</summary>
public class InvitacionApertura
{
    public Guid InvitacionId { get; set; }
    public Guid VisitanteId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

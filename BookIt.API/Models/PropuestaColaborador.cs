namespace BookIt.API.Models;

public enum EstadoColaborador
{
    Pendiente,
    Aceptado,
    Rechazado
}

public class PropuestaColaborador
{
    public Guid PropuestaId { get; set; }
    public Guid UserId { get; set; }
    public EstadoColaborador Estado { get; set; } = EstadoColaborador.Pendiente;
    public DateTime FechaSolicitud { get; set; } = DateTime.UtcNow;

    public Propuesta? Propuesta { get; set; }
    public User? User { get; set; }
}

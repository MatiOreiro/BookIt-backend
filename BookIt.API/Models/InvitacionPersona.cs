namespace BookIt.API.Models;

public class InvitacionPersona
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RespuestaId { get; set; }
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Quien respondió; el resto son acompañantes.</summary>
    public bool EsTitular { get; set; }
    public int Orden { get; set; }

    public bool NoAlcohol { get; set; }
    public bool Vegetariano { get; set; }
    public bool Vegano { get; set; }
    public bool Celiaco { get; set; }
    public string? Otra { get; set; }
}

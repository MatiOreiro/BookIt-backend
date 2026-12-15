namespace BookIt.API.DTOs;

/// <summary>Vista pública de una propuesta: sin contacto del dueño ni identificadores internos.</summary>
public class PropuestaCompartidaDto
{
    public string Nombre { get; set; } = string.Empty;
    public string DuenoNombre { get; set; } = string.Empty;
    public ItemCompartidoDto Salon { get; set; } = new();
    public List<ItemCompartidoDto> Servicios { get; set; } = new();
    public decimal TotalEstimado { get; set; }

    /// <summary>Null (sin pedido), "dueño", "Pendiente", "Aceptado" o "Rechazado".</summary>
    public string? MiAcceso { get; set; }

    /// <summary>Solo para el dueño y los colaboradores aceptados.</summary>
    public Guid? PropuestaId { get; set; }
}

public class ItemCompartidoDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string TipoServicio { get; set; } = string.Empty;
    public decimal PrecioMinimo { get; set; }
    public bool Activo { get; set; }
}

public class ResolverColaboradorDto
{
    public bool Aceptar { get; set; }
}

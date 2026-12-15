using System.ComponentModel.DataAnnotations;

namespace BookIt.API.DTOs;

public class RenamePropuestaDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [MaxLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Versión que el usuario estaba viendo al hacer el cambio.</summary>
    public int Version { get; set; }
}

public class PropuestaItemInputDto
{
    public Guid ServiceId { get; set; }

    /// <summary>Versión que el usuario estaba viendo al hacer el cambio.</summary>
    public int Version { get; set; }
}

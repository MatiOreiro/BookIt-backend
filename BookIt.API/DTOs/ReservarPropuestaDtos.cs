using System.ComponentModel.DataAnnotations;

namespace BookIt.API.DTOs;

public class ReservarPropuestaDto
{
    /// <summary>Versión que el usuario estaba viendo.</summary>
    public int Version { get; set; }

    /// <summary>Día del evento en Uruguay.</summary>
    public DateOnly Fecha { get; set; }

    /// <summary>Todos los elementos sin reservar, cada uno con su horario.</summary>
    [Required(ErrorMessage = "Faltan los horarios de los elementos.")]
    public List<HorarioItemDto> Items { get; set; } = new();
}

public class HorarioItemDto
{
    public Guid ItemId { get; set; }

    /// <summary>Hora en Uruguay, en punto o y media, como "20:00".</summary>
    [Required(ErrorMessage = "Falta el horario.")]
    [RegularExpression(@"^([01]\d|2[0-3]):(00|30)$", ErrorMessage = "El horario debe ser en punto o y media.")]
    public string Hora { get; set; } = string.Empty;

    /// <summary>Precio que vio el usuario. Se usa solo al reservar: si cambió, no se envía nada.</summary>
    public decimal PrecioVisto { get; set; }
}

public class VerificacionDto
{
    public List<VerificacionItemDto> Items { get; set; } = new();

    /// <summary>Null si algún elemento no tiene precio guardado.</summary>
    public decimal? TotalAnterior { get; set; }
    public decimal TotalActual { get; set; }
    public bool PuedeReservar { get; set; }
}

public class VerificacionItemDto
{
    public Guid ItemId { get; set; }
    public Guid ServiceId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool EsSalon { get; set; }
    public string Hora { get; set; } = string.Empty;
    public bool Disponible { get; set; }
    public string? Motivo { get; set; }
    public decimal? PrecioAnterior { get; set; }
    public decimal PrecioActual { get; set; }
    public List<AlternativaDto> Alternativas { get; set; } = new();
}

public class AlternativaDto
{
    public Guid ServiceId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public decimal PrecioMinimo { get; set; }
}

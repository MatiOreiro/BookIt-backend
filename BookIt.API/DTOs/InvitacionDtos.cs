using System.ComponentModel.DataAnnotations;

namespace BookIt.API.DTOs;

public class GrupoDto
{
    public string Clave { get; set; } = string.Empty;
    public string Etiqueta { get; set; } = string.Empty;
    public int Cantidad { get; set; }
}

public class PersonaDto
{
    [Required(ErrorMessage = "Falta un nombre.")]
    [MaxLength(100, ErrorMessage = "Los nombres no pueden superar los 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;
    public bool NoAlcohol { get; set; }
    public bool Vegetariano { get; set; }
    public bool Vegano { get; set; }
    public bool Celiaco { get; set; }

    [MaxLength(100, ErrorMessage = "Cada excepción puede tener hasta 100 caracteres.")]
    public string? Otra { get; set; }
}

/// <summary>Todo lo que ve el organizador. Nunca incluye los códigos personales de los invitados.</summary>
public class PanelInvitacionDto
{
    public string Nombre { get; set; } = string.Empty;
    public DateOnly? Fecha { get; set; }
    public string? Hora { get; set; }

    /// <summary>Código del link general. Null si la invitación todavía no se creó.</summary>
    public string? Token { get; set; }
    public string Estado { get; set; } = string.Empty;

    /// <summary>Lo que eligió el dueño, aunque la invitación esté en pausa o finalizada.</summary>
    public bool Abierta { get; set; }
    public int Aperturas { get; set; }
    public int Aceptaron { get; set; }
    public int NoVan { get; set; }
    public int Personas { get; set; }
    public int? Capacidad { get; set; }
    public List<GrupoDto> Grupos { get; set; } = new();
    public List<GrupoDto> Totales { get; set; } = new();
    public List<RespuestaPanelDto> Respuestas { get; set; } = new();
}

public class RespuestaPanelDto
{
    public Guid Id { get; set; }
    public bool Asiste { get; set; }
    public DateTime Fecha { get; set; }
    public bool NombreRepetido { get; set; }

    /// <summary>La primera es quien respondió.</summary>
    public List<PersonaDto> Personas { get; set; } = new();
}

public class CambiarInvitacionDto
{
    public bool Abierta { get; set; }
}

public class InvitacionPublicaDto
{
    /// <summary>Identifica la invitación en el navegador aunque se renueve el link. No da acceso a nada.</summary>
    public string Clave { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Organizador { get; set; } = string.Empty;
    public DateOnly? Fecha { get; set; }
    public string? Hora { get; set; }
    public string Salon { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;

    /// <summary>Por qué no se puede responder, o null si está abierta.</summary>
    public string? Mensaje { get; set; }
}

public class AperturaDto
{
    public Guid VisitanteId { get; set; }
}

public class ResponderDto
{
    public Guid EnvioId { get; set; }
    public bool Asiste { get; set; }

    /// <summary>La primera es quien responde.</summary>
    [Required(ErrorMessage = "Falta tu nombre.")]
    [MinLength(1, ErrorMessage = "Falta tu nombre.")]
    [MaxLength(11, ErrorMessage = "Podés sumar hasta 10 acompañantes.")]
    public List<PersonaDto> Personas { get; set; } = new();
}

public class MiRespuestaDto
{
    public InvitacionPublicaDto Invitacion { get; set; } = new();
    public bool Asiste { get; set; }
    public List<PersonaDto> Personas { get; set; } = new();
}

using BookIt.API.DTOs;

namespace BookIt.API.Services.Interfaces;

/// <summary>Lo que puede hacer un invitado con el link general o con el código de su respuesta.</summary>
public interface IInvitacionPublicaService
{
    Task<InvitacionPublicaDto> GetAsync(string token);

    /// <summary>Cuenta una vez cada navegador. No cuenta al dueño.</summary>
    Task RegistrarAperturaAsync(string token, Guid visitanteId, Guid? userId);

    /// <summary>Guarda la respuesta y devuelve su código. Repetir el mismo EnvioId no crea otra.</summary>
    Task<string> ResponderAsync(string token, ResponderDto dto);
    Task<MiRespuestaDto> GetRespuestaAsync(string codigo);
    Task<MiRespuestaDto> CambiarRespuestaAsync(string codigo, ResponderDto dto);
}

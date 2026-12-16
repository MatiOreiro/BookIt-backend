using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BookIt.API.DTOs;
using BookIt.API.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace BookIt.API.Controllers;

/// <summary>Endpoints sin sesión para los invitados: el acceso lo da el código del link.</summary>
[ApiController]
[Route("invitaciones")]
public class InvitacionesController : ControllerBase
{
    private readonly IInvitacionPublicaService _invitacionService;

    public InvitacionesController(IInvitacionPublicaService invitacionService)
    {
        _invitacionService = invitacionService;
    }

    [HttpGet("{token}")]
    [ProducesResponseType(typeof(InvitacionPublicaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(string token) => Ok(await _invitacionService.GetAsync(token));

    [HttpPost("{token}/apertura")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RegisterOpening(string token, [FromBody] AperturaDto dto)
    {
        var rawUserId = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        await _invitacionService.RegistrarAperturaAsync(token, dto.VisitanteId, Guid.TryParse(rawUserId, out var id) ? id : null);
        return NoContent();
    }

    [HttpPost("{token}/respuestas")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reply(string token, [FromBody] ResponderDto dto) =>
        Ok(new { codigo = await _invitacionService.ResponderAsync(token, dto) });

    [HttpGet("respuestas/{codigo}")]
    [ProducesResponseType(typeof(MiRespuestaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReply(string codigo) => Ok(await _invitacionService.GetRespuestaAsync(codigo));

    [HttpPut("respuestas/{codigo}")]
    [ProducesResponseType(typeof(MiRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateReply(string codigo, [FromBody] ResponderDto dto) =>
        Ok(await _invitacionService.CambiarRespuestaAsync(codigo, dto));
}

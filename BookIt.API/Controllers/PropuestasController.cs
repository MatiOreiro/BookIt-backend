using BookIt.API.DTOs;
using BookIt.API.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace BookIt.API.Controllers;

[ApiController]
[Route("propuestas")]
public class PropuestasController : ControllerBase
{
    private readonly IPropuestaService _propuestaService;
    private readonly IPropuestaAccesoService _accesoService;
    private readonly IPropuestaReservaService _reservaService;
    private readonly IInvitacionService _invitacionService;

    public PropuestasController(
        IPropuestaService propuestaService,
        IPropuestaAccesoService accesoService,
        IPropuestaReservaService reservaService,
        IInvitacionService invitacionService)
    {
        _propuestaService = propuestaService;
        _accesoService = accesoService;
        _reservaService = reservaService;
        _invitacionService = invitacionService;
    }

    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreatePropuestaDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        var propuesta = await _propuestaService.CreateAsync(currentUserId.Value, dto);
        return StatusCode(StatusCodes.Status201Created, propuesta);
    }

    [HttpGet("mis-propuestas")]
    [Authorize]
    [ProducesResponseType(typeof(IEnumerable<PropuestaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyPropuestas()
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        var propuestas = await _propuestaService.GetByUserIdAsync(currentUserId.Value);
        return Ok(propuestas);
    }

    [HttpGet("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _propuestaService.GetByIdAsync(currentUserId.Value, id));
    }

    [HttpPut("{id:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Rename(Guid id, [FromBody] RenamePropuestaDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _propuestaService.RenameAsync(currentUserId.Value, id, dto));
    }

    [HttpPost("{id:guid}/items")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddItem(Guid id, [FromBody] PropuestaItemInputDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _propuestaService.AddItemAsync(currentUserId.Value, id, dto));
    }

    [HttpPut("{id:guid}/items/{itemId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReplaceItem(Guid id, Guid itemId, [FromBody] PropuestaItemInputDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _propuestaService.ReplaceItemAsync(currentUserId.Value, id, itemId, dto));
    }

    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RemoveItem(Guid id, Guid itemId, [FromQuery] int version)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _propuestaService.RemoveItemAsync(currentUserId.Value, id, itemId, version));
    }

    [HttpDelete("{id:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        await _propuestaService.DeleteAsync(currentUserId.Value, id);
        return NoContent();
    }

    [HttpPost("{id:guid}/link")]
    [Authorize]
    public async Task<IActionResult> CreateLink(Guid id, [FromQuery] bool renovar = false)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(new { shareToken = await _accesoService.GetOrCreateLinkAsync(currentUserId.Value, id, renovar) });
    }

    [HttpDelete("{id:guid}/link")]
    [Authorize]
    public async Task<IActionResult> DisableLink(Guid id)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        await _accesoService.DisableLinkAsync(currentUserId.Value, id);
        return NoContent();
    }

    [HttpGet("compartida/{token}")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PropuestaCompartidaDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetShared(string token) =>
        Ok(await _accesoService.GetSharedAsync(token, GetCurrentUserId()));

    [HttpPost("compartida/{token}/solicitar-acceso")]
    [Authorize]
    public async Task<IActionResult> RequestAccess(string token)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(new { miAcceso = await _accesoService.RequestAccessAsync(token, currentUserId.Value) });
    }

    [HttpPut("{id:guid}/colaboradores/{userId:guid}")]
    [Authorize]
    public async Task<IActionResult> ResolveCollaborator(Guid id, Guid userId, [FromBody] ResolverColaboradorDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        await _accesoService.ResolveRequestAsync(currentUserId.Value, id, userId, dto.Aceptar);
        return Ok(await _propuestaService.GetByIdAsync(currentUserId.Value, id));
    }

    [HttpDelete("{id:guid}/colaboradores/{userId:guid}")]
    [Authorize]
    public async Task<IActionResult> RemoveCollaborator(Guid id, Guid userId)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        await _accesoService.RemoveCollaboratorAsync(currentUserId.Value, id, userId);
        return NoContent();
    }

    [HttpPost("{id:guid}/verificar")]
    [Authorize]
    [ProducesResponseType(typeof(VerificacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Verify(Guid id, [FromBody] ReservarPropuestaDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _reservaService.VerificarAsync(currentUserId.Value, id, dto));
    }

    [HttpPost("{id:guid}/reservar")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reserve(Guid id, [FromBody] ReservarPropuestaDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _reservaService.ReservarAsync(currentUserId.Value, id, dto));
    }

    [HttpDelete("{id:guid}/items/{itemId:guid}/solicitud")]
    [Authorize]
    [ProducesResponseType(typeof(PropuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelRequest(Guid id, Guid itemId, [FromQuery] int version)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _reservaService.CancelarSolicitudAsync(currentUserId.Value, id, itemId, version));
    }

    [HttpGet("{id:guid}/invitacion")]
    [Authorize]
    [ProducesResponseType(typeof(PanelInvitacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInvitation(Guid id)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _invitacionService.GetPanelAsync(currentUserId.Value, id));
    }

    [HttpPost("{id:guid}/invitacion")]
    [Authorize]
    [ProducesResponseType(typeof(PanelInvitacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> CreateInvitation(Guid id, [FromQuery] bool renovar = false)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _invitacionService.GetOrCreateAsync(currentUserId.Value, id, renovar));
    }

    [HttpPut("{id:guid}/invitacion")]
    [Authorize]
    [ProducesResponseType(typeof(PanelInvitacionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateInvitation(Guid id, [FromBody] CambiarInvitacionDto dto)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        return Ok(await _invitacionService.SetAbiertaAsync(currentUserId.Value, id, dto.Abierta));
    }

    [HttpDelete("{id:guid}/invitacion/respuestas/{respuestaId:guid}")]
    [Authorize]
    public async Task<IActionResult> RemoveInvitationReply(Guid id, Guid respuestaId)
    {
        var currentUserId = GetCurrentUserId();
        if (currentUserId == null)
            return Unauthorized();

        await _invitacionService.RemoveRespuestaAsync(currentUserId.Value, id, respuestaId);
        return NoContent();
    }

    private Guid? GetCurrentUserId()
    {
        var rawUserId = User.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        return Guid.TryParse(rawUserId, out var userId) ? userId : null;
    }
}

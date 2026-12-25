using Microsoft.AspNetCore.Mvc;
using TicketRush.Api.Contracts.Holds;
using TicketRush.Application.Holds;

namespace TicketRush.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class HoldsController : ControllerBase
{
    private readonly HoldService _holdService;

    public HoldsController(HoldService holdService)
    {
        _holdService = holdService;
    }
    // TODO(TR-2): TEMPORARY — userId will be read from JWT (User)
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromHeader(Name = "X-User-Id")] string userId,
        [FromBody] CreateHoldRequest request,
        CancellationToken cancellationToken)
    {
        int? holdId = await _holdService.CreateAsync(userId, request.SeatIds, cancellationToken);
        if (holdId is null)
        {
            return NotFound();
        }
        return Created($"/api/holds/{holdId}", new { id = holdId });
    }
}


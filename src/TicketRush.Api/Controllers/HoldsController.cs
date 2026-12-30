using Microsoft.AspNetCore.Mvc;
using TicketRush.Api.Contracts.Holds;
using TicketRush.Application.Holds;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
namespace TicketRush.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class HoldsController : ControllerBase
{
    private readonly HoldService _holdService;

    public HoldsController(HoldService holdService)
    {
        _holdService = holdService;
    }
    
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateHoldRequest request,
        CancellationToken cancellationToken)
    {
        string userId = User.FindFirstValue("sub")
            ?? throw new InvalidOperationException("Authenticated user has no 'sub' claim.");

        int? holdId = await _holdService.CreateAsync(userId, request.SeatIds, cancellationToken);
        if (holdId is null)
        {
            return NotFound();
        }
        return Created($"/api/holds/{holdId}", new { id = holdId });
    }
}


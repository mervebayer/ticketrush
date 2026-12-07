using Microsoft.AspNetCore.Mvc;
using TicketRush.Api.Contracts.Events;
using TicketRush.Application.Events;

namespace TicketRush.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class EventsController : ControllerBase
{
    private readonly EventService _eventService;

    public EventsController(EventService eventService)
    {
        _eventService = eventService;
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateEventRequest request, CancellationToken cancellationToken)
    {
        int eventId = await _eventService.CreateAsync(request.Name, request.StartAt, request.Location, cancellationToken);
        return Created($"/api/events/{eventId}", new { id = eventId });
    }
}


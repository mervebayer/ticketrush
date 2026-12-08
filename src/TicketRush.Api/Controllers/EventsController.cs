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
        return CreatedAtAction(nameof(GetById), new { id = eventId }, new { id = eventId });
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EventResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        EventDetails? eventDetails = await _eventService.GetDetailsAsync(id, cancellationToken);
        if (eventDetails is null)
        {
            return NotFound();
        }

        var response = new EventResponse(eventDetails.Id, eventDetails.Name, eventDetails.StartAt, eventDetails.Location);
        return response;
    }

}


namespace TicketRush.Api.Contracts.Events;

public record class EventResponse(
    int Id,
    string Name,
    DateTimeOffset StartAt,
    string Location
);

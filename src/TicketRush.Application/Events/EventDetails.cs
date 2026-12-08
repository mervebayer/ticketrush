namespace TicketRush.Application.Events;

public record class EventDetails(
    int Id,
    string Name,
    DateTimeOffset StartAt,
    string Location
);
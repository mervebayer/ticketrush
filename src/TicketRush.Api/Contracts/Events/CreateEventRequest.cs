namespace TicketRush.Api.Contracts.Events;

public record class CreateEventRequest(string Name, DateTimeOffset StartAt, string Location);
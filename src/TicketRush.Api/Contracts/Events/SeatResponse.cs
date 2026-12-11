namespace TicketRush.Api.Contracts.Events;

public record SeatResponse(int Id, string Row, int SeatNumber, decimal Price);
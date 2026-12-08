namespace TicketRush.Application.Events;

public record class NewSeat(string Row, int SeatNumber, decimal Price);
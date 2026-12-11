namespace TicketRush.Application.Events;

public record class SeatPage(
    IReadOnlyList<SeatListItem> Seats,
    SeatCursor? NextCursor
);

using System;

namespace TicketRush.Application.Events;

public record class SeatListItem(
    int Id,
    string Row,
    int SeatNumber,
    decimal Price
);

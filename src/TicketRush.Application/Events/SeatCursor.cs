using System;

namespace TicketRush.Application.Events;

public record class SeatCursor(
    string Row,
    int SeatNumber
);

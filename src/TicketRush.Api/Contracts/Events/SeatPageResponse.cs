namespace TicketRush.Api.Contracts.Events;

public record SeatPageResponse(IReadOnlyList<SeatResponse> Seats, string? NextCursor);
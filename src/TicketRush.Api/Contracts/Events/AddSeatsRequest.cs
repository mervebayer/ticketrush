using System.ComponentModel.DataAnnotations;

namespace TicketRush.Api.Contracts.Events;

public record class AddSeatsRequest(
    [Required, MinLength(1), MaxLength(500)] IReadOnlyList<SeatRequest> Seats);
public record class SeatRequest(
    [Required, MaxLength(10)] string Row,
    [Required, Range(1, 1_000_000)] int? SeatNumber,
    [Required, Range(0, 1_000_000)] decimal? Price);


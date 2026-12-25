using System.ComponentModel.DataAnnotations;

namespace TicketRush.Api.Contracts.Holds;

public record class CreateHoldRequest([Required, MinLength(1)] int[] SeatIds);

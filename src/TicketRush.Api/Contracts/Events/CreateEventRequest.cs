using System.ComponentModel.DataAnnotations;

namespace TicketRush.Api.Contracts.Events;

public record class CreateEventRequest(
    [Required, MaxLength(100)] string Name,
    DateTimeOffset StartAt,
    [Required, MaxLength(200)] string Location);
using System.ComponentModel.DataAnnotations;
namespace TicketRush.Application.Holds;

public sealed class HoldOptions
{
    public const string SectionName = "Holds";

    /// <summary>How long a hold keeps its seats before it expires.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "01:00:00")]
    public TimeSpan Duration { get; init; } = TimeSpan.FromMinutes(7);

    /// <summary>How often the expiration job looks for expired holds.</summary>
    [Range(typeof(TimeSpan), "00:00:05", "00:10:00")]
    public TimeSpan ExpirationInterval { get; init; } = TimeSpan.FromSeconds(30);
}

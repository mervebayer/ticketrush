namespace TicketRush.Domain.Holds;

public class Hold
{
    public const int MaxSeatsPerUserPerEvent = 4;
    public int Id { get; private set; }
    public string UserId { get; private set; }
    public HoldStatus Status { get; private set; } = HoldStatus.Held;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }

    private readonly List<HoldSeat> _seats = [];
    public IReadOnlyCollection<HoldSeat> Seats => _seats.AsReadOnly();

    private Hold() { UserId = null!; }
    public Hold(string userId, IEnumerable<int> seatIds, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        var seatIdList = seatIds.ToList();
        if (seatIdList.Count == 0)
        {
            throw new ArgumentException("Seat IDs cannot be empty.", nameof(seatIds));
        }

        if (seatIdList.Count != seatIdList.Distinct().Count())
        {
            throw new DomainException("Seat IDs must be unique.");
        }
        if (seatIdList.Count > MaxSeatsPerUserPerEvent)
        {
            throw new DomainException($"A hold cannot contain more than {MaxSeatsPerUserPerEvent} seats.");
        }

        UserId = userId;
        CreatedAt = now;
        ExpiresAt = now.AddMinutes(10);

        foreach (var id in seatIdList)
        {
            _seats.Add(new HoldSeat(id));
        }
    }


}

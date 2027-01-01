namespace TicketRush.Domain.Events;

public class Seat
{
    public int Id { get; private set; }
    public int EventId { get; private set; }
    public int SeatNumber { get; private set; }
    public string Row { get; private set; }
    public decimal Price { get; private set; }
    public byte[] Version { get; private set; } = [];
    public SeatStatus Status { get; private set; } = SeatStatus.Available;
    private Seat()
    {
        Row = null!;
    }
    internal Seat(int seatNumber, string row, decimal price)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(row);
        ArgumentOutOfRangeException.ThrowIfNegative(price);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seatNumber);

        SeatNumber = seatNumber;
        Row = row.Trim().ToUpperInvariant();
        Price = price;
    }

    public void Hold()
    {
        if (Status != SeatStatus.Available)
            throw new ConflictException("Seat is not available for hold.");

        Status = SeatStatus.Held;
    }
    public void Release()
    {
        if (Status != SeatStatus.Held)
            throw new DomainException("Only a held seat can be released.");

        Status = SeatStatus.Available;
    }
}

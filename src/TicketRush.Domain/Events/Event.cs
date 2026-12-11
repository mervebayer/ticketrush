namespace TicketRush.Domain.Events;

public class Event
{
    public int Id { get; private set; }
    public string Name { get; private set; }
    public DateTimeOffset StartAt { get; private set; }
    public string Location { get; private set; }
    private readonly List<Seat> _seats = [];
    public IReadOnlyCollection<Seat> Seats => _seats.AsReadOnly();
    private Event()
    {
        Name = null!;
        Location = null!;
    }
    public Event(string name, DateTimeOffset startAt, string location, DateTimeOffset now)
    {

        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(location);
        if (startAt <= now)
            throw new DomainException("Başlangıç tarihi gelecekte olmalı.");

        Name = name;
        StartAt = startAt;
        Location = location;
    }

    public void AddSeat(int seatNumber, string row, decimal price)
    {
        var seat = new Seat(seatNumber, row, price);
        if (_seats.Any(s => s.SeatNumber == seat.SeatNumber && s.Row == seat.Row))
            throw new DomainException("This seat is already added.");
        _seats.Add(seat);
    }
}
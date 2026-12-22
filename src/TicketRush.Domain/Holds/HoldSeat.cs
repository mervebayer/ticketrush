namespace TicketRush.Domain.Holds;

public class HoldSeat
{
    public int HoldId { get; private set; }
    public int SeatId { get; private set; }
    private HoldSeat() { }
    internal HoldSeat(int seatId)
    {
        SeatId = seatId;
    }
}

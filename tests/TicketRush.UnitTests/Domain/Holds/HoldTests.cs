using TicketRush.Domain;
using TicketRush.Domain.Holds;

namespace TicketRush.UnitTests.Domain.Holds;

public class HoldTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_WithValidData_CreatesHeldHold()
    {
        // Act
        var sut = new Hold("user-7", [3, 5], Now);

        // Assert
        Assert.Equal("user-7", sut.UserId);
        Assert.Equal(HoldStatus.Held, sut.Status);
        Assert.Equal(Now, sut.CreatedAt);
        Assert.Equal(Now.AddMinutes(10), sut.ExpiresAt);
        Assert.Equal([3, 5], sut.Seats.Select(s => s.SeatId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WithEmptyUserId_Throws(string userId)
    {
        Assert.Throws<ArgumentException>(() => new Hold(userId, [1], Now));
    }

    [Fact]
    public void Constructor_WithNullUserId_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Hold(null!, [1], Now));
    }

    [Fact]
    public void Constructor_WithNoSeats_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Hold("user-7", [], Now));
    }

    [Theory]
    [InlineData(new[] { 3, 3 })]
    [InlineData(new[] { 1, 2, 1 })]
    public void Constructor_WithDuplicateSeatIds_Throws(int[] seatIds)
    {
        Assert.Throws<DomainException>(() => new Hold("user-7", seatIds, Now));
    }

    [Fact]
    public void Constructor_WithMaxSeats_CreatesHold()
    {
        int[] seatIds = [.. Enumerable.Range(1, Hold.MaxSeatsPerUserPerEvent)];

        var sut = new Hold("user-7", seatIds, Now);

        Assert.Equal(Hold.MaxSeatsPerUserPerEvent, sut.Seats.Count);
    }

    [Fact]
    public void Constructor_WithMoreThanMaxSeats_Throws()
    {
        int[] seatIds = [.. Enumerable.Range(1, Hold.MaxSeatsPerUserPerEvent + 1)];

        Assert.Throws<DomainException>(() => new Hold("user-7", seatIds, Now));
    }
}

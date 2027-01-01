using TicketRush.Domain;
using TicketRush.Domain.Holds;

namespace TicketRush.UnitTests.Domain.Holds;

public class HoldTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(7);

    [Fact]
    public void Constructor_WithValidData_CreatesHeldHold()
    {
        // Act
        var sut = new Hold("user-7", [3, 5], Now, Duration);

        // Assert
        Assert.Equal("user-7", sut.UserId);
        Assert.Equal(HoldStatus.Held, sut.Status);
        Assert.Equal(Now, sut.CreatedAt);
        Assert.Equal(Now.Add(Duration), sut.ExpiresAt);
        Assert.Equal([3, 5], sut.Seats.Select(s => s.SeatId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WithEmptyUserId_Throws(string userId)
    {
        Assert.Throws<ArgumentException>(() => new Hold(userId, [1], Now, Duration));
    }

    [Fact]
    public void Constructor_WithNullUserId_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Hold(null!, [1], Now, Duration));
    }

    [Fact]
    public void Constructor_WithNoSeats_Throws()
    {
        Assert.Throws<ArgumentException>(() => new Hold("user-7", [], Now, Duration));
    }

    [Theory]
    [InlineData(new[] { 3, 3 })]
    [InlineData(new[] { 1, 2, 1 })]
    public void Constructor_WithDuplicateSeatIds_Throws(int[] seatIds)
    {
        Assert.Throws<DomainException>(() => new Hold("user-7", seatIds, Now, Duration));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WithNonPositiveDuration_Throws(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new Hold("user-7", [1], Now, TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void Constructor_WithMaxSeats_CreatesHold()
    {
        int[] seatIds = [.. Enumerable.Range(1, Hold.MaxSeatsPerUserPerEvent)];

        var sut = new Hold("user-7", seatIds, Now, Duration);

        Assert.Equal(Hold.MaxSeatsPerUserPerEvent, sut.Seats.Count);
    }

    [Fact]
    public void Constructor_WithMoreThanMaxSeats_Throws()
    {
        int[] seatIds = [.. Enumerable.Range(1, Hold.MaxSeatsPerUserPerEvent + 1)];

        Assert.Throws<DomainException>(() => new Hold("user-7", seatIds, Now, Duration));
    }

    [Fact]
    public void Expire_ExactlyAtExpiresAt_SetsStatusToExpired()
    {
        // Arrange
        var sut = new Hold("user-7", [1], Now, Duration);

        // Act
        sut.Expire(sut.ExpiresAt);

        // Assert
        Assert.Equal(HoldStatus.Expired, sut.Status);
    }

    [Fact]
    public void Expire_AfterExpiresAt_SetsStatusToExpired()
    {
        // Arrange
        var sut = new Hold("user-7", [1], Now, Duration);

        // Act
        sut.Expire(sut.ExpiresAt.AddMinutes(1));

        // Assert
        Assert.Equal(HoldStatus.Expired, sut.Status);
    }

    [Fact]
    public void Expire_BeforeExpiresAt_Throws_AndStaysHeld()
    {
        // Arrange
        var sut = new Hold("user-7", [1], Now, Duration);

        // Act & Assert
        Assert.Throws<DomainException>(() => sut.Expire(sut.ExpiresAt.AddTicks(-1)));
        Assert.Equal(HoldStatus.Held, sut.Status);
    }

    [Fact]
    public void Expire_WhenAlreadyExpired_Throws()
    {
        // Arrange
        var sut = new Hold("user-7", [1], Now, Duration);
        sut.Expire(sut.ExpiresAt);

        // Act & Assert
        Assert.Throws<DomainException>(() => sut.Expire(sut.ExpiresAt.AddMinutes(5)));
        Assert.Equal(HoldStatus.Expired, sut.Status);
    }
}

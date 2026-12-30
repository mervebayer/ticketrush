using TicketRush.Domain;
using TicketRush.Domain.Events;

namespace TicketRush.UnitTests.Domain.Events;

public class SeatHoldTests
{
    private static Seat CreateSeat()
    {
        DateTimeOffset now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var ev = new Event("Test Event", now.AddDays(10), "Test Location", now);
        ev.AddSeat(1, "A", 100m);
        return Assert.Single(ev.Seats);
    }

    [Fact]
    public void NewSeat_IsAvailable()
    {
        // Arrange & Act
        var sut = CreateSeat();

        // Assert
        Assert.Equal(SeatStatus.Available, sut.Status);
    }

    [Fact]
    public void Hold_WhenAvailable_SetsStatusToHeld()
    {
        // Arrange
        var sut = CreateSeat();

        // Act
        sut.Hold();

        // Assert
        Assert.Equal(SeatStatus.Held, sut.Status);
    }

    [Fact]
    public void Hold_WhenAlreadyHeld_Throws()
    {
        // Arrange
        var sut = CreateSeat();
        sut.Hold();

        // Act & Assert
        Assert.Throws<ConflictException>(sut.Hold);
        Assert.Equal(SeatStatus.Held, sut.Status);
    }
}

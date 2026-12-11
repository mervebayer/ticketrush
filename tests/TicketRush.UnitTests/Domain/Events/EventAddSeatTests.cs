using TicketRush.Domain;
using TicketRush.Domain.Events;

namespace TicketRush.UnitTests.Domain.Events;

public class EventAddSeatTests
{
    private static Event CreateEvent()
    {
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        return new Event("Test Event", now.AddDays(10), "Test Location", now);
    }

    [Fact]
    public void AddSeat_WithValidData_AddsSeat()
    {
        // Arrange
        var sut = CreateEvent();

        // Act
        sut.AddSeat(5, "A", 250m);

        // Assert
        Seat seat = Assert.Single(sut.Seats);
        Assert.Equal("A", seat.Row);
        Assert.Equal(5, seat.SeatNumber);
        Assert.Equal(250m, seat.Price);
    }

    [Theory]
    [InlineData("a", "A")]
    [InlineData(" b ", "B")]
    [InlineData("vip", "VIP")]
    public void AddSeat_NormalizesRow(string row, string expectedRow)
    {
        // Arrange
        var sut = CreateEvent();

        // Act
        sut.AddSeat(1, row, 100m);

        // Assert
        Seat seat = Assert.Single(sut.Seats);
        Assert.Equal(expectedRow, seat.Row);
    }

    [Fact]
    public void AddSeat_WithDuplicateSeat_Throws()
    {
        // Arrange
        var sut = CreateEvent();
        sut.AddSeat(1, "A", 100m);

        // Act & Assert
        Assert.Throws<DomainException>(() => sut.AddSeat(1, "A", 100m));
        Assert.Single(sut.Seats);
    }

    [Theory]
    [InlineData("a")]
    [InlineData(" A ")]
    [InlineData("a ")]
    public void AddSeat_WithDuplicateSeatInDifferentCase_Throws(string duplicateRow)
    {
        // Arrange
        var sut = CreateEvent();
        sut.AddSeat(1, "A", 100m);

        // Act & Assert
        Assert.Throws<DomainException>(() => sut.AddSeat(1, duplicateRow, 100m));
    }

    [Fact]
    public void AddSeat_WithSameNumberInDifferentRow_AddsBoth()
    {
        // Arrange
        var sut = CreateEvent();

        // Act
        sut.AddSeat(1, "A", 100m);
        sut.AddSeat(1, "B", 100m);

        // Assert
        Assert.Equal(2, sut.Seats.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddSeat_WithInvalidRow_Throws(string? row)
    {
        // Arrange
        var sut = CreateEvent();

        // Act & Assert
        Assert.ThrowsAny<ArgumentException>(() => sut.AddSeat(1, row!, 100m));
        Assert.Empty(sut.Seats);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddSeat_WithNonPositiveSeatNumber_Throws(int seatNumber)
    {
        // Arrange
        var sut = CreateEvent();

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => sut.AddSeat(seatNumber, "A", 100m));
    }

    [Fact]
    public void AddSeat_WithNegativePrice_Throws()
    {
        // Arrange
        var sut = CreateEvent();

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => sut.AddSeat(1, "A", -0.01m));
    }

    [Fact]
    public void AddSeat_WithZeroPrice_AddsSeat()
    {
        // Arrange
        var sut = CreateEvent();

        // Act
        sut.AddSeat(1, "A", 0m);

        // Assert
        Seat seat = Assert.Single(sut.Seats);
        Assert.Equal(0m, seat.Price);
    }
}

using TicketRush.Domain;
using TicketRush.Domain.Events;

namespace TicketRush.UnitTests.Domain.Events;

public class EventTests
{
    [Fact]
    public void Constructor_WithValidData_SetsProperties()
    {
        // Arrange
        string name = "Test Event";
        string location = "Test Location";
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset startAt = now.AddDays(10);

        // Act 
        var sut = new Event(name, startAt, location, now);

        // Assert
        Assert.Equal(name, sut.Name);
        Assert.Equal(startAt, sut.StartAt);
        Assert.Equal(location, sut.Location);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WithInvalidName_Throws(string? name)
    {
        // Arrange
        // (now, startAt, location, price: mutlu yol testindekiyle aynı)
        string location = "Test Location";
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset startAt = now.AddDays(10);

        // Act & Assert  
        Assert.ThrowsAny<ArgumentException>(() => new Event(name!, startAt, location, now));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WithInvalidLocation_Throws(string? location)
    {
        // Arrange
        string name = "Test Event";
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset startAt = now.AddDays(10);

        // Act & Assert  
        Assert.ThrowsAny<ArgumentException>(() => new Event(name, startAt, location!, now));
    }


    [Fact]
    public void Constructor_WithPastStartAt_Throws()
    {
        // Arrange
        string location = "Test Location";
        string name = "Test Event";
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset startAt = now.AddDays(-1);

        // Act & Assert  
        Assert.Throws<DomainException>(() => new Event(name, startAt, location, now));
    }

    [Fact]
    public void Constructor_WithStartAtEqualToNow_Throws()
    {
        // Arrange
        string location = "Test Location";
        string name = "Test Event";
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset startAt = now;

        // Act & Assert  
        Assert.Throws<DomainException>(() => new Event(name, startAt, location, now));
    }

    [Fact]
    public void Constructor_WithStartAtOneTickAfterNow_CreatesEvent()
    {
        // Arrange
        string location = "Test Location";
        string name = "Test Event";
        DateTimeOffset now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset startAt = now.AddTicks(1);

        // Act
        var sut = new Event(name, startAt, location, now);

        // Assert
        Assert.Equal(startAt, sut.StartAt);
    }
}

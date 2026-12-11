using System.Net;
using System.Net.Http.Json;
using TicketRush.Api.Contracts.Events;

namespace TicketRush.IntegrationTests.Events;

[Collection(ApiCollection.Name)]
public class SeatsApiTests
{
    private readonly HttpClient _client;

    public SeatsApiTests(TicketRushApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    private sealed record CreatedEvent(int Id);

    private async Task<int> CreateEventAsync()
    {
        var request = new CreateEventRequest("Seats Test Concert", DateTimeOffset.UtcNow.AddDays(30), "Test Arena");
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/events", request);
        response.EnsureSuccessStatusCode();
        CreatedEvent? created = await response.Content.ReadFromJsonAsync<CreatedEvent>();
        return created!.Id;
    }

    private Task<HttpResponseMessage> AddSeatsAsync(int eventId, params SeatRequest[] seats)
    {
        return _client.PostAsJsonAsync($"/api/events/{eventId}/seats", new AddSeatsRequest(seats));
    }

    [Fact]
    public async Task GetSeats_WalksAllPagesInOrder()
    {
        // Arrange: 5 seats, deliberately added out of order
        int eventId = await CreateEventAsync();
        HttpResponseMessage addResponse = await AddSeatsAsync(eventId,
            new SeatRequest("B", 2, 100m),
            new SeatRequest("A", 1, 100m),
            new SeatRequest("C", 1, 100m),
            new SeatRequest("B", 1, 100m),
            new SeatRequest("A", 2, 100m));
        Assert.Equal(HttpStatusCode.NoContent, addResponse.StatusCode);

        // Round 1: no cursor -> first page
        SeatPageResponse page1 = await GetPageAsync($"/api/events/{eventId}/seats?pageSize=2");
        Assert.Equal(["A-1", "A-2"], Labels(page1));
        Assert.NotNull(page1.NextCursor);

        // Round 2: send back the cursor we were given
        SeatPageResponse page2 = await GetPageAsync($"/api/events/{eventId}/seats?pageSize=2&after={page1.NextCursor}");
        Assert.Equal(["B-1", "B-2"], Labels(page2));
        Assert.NotNull(page2.NextCursor);

        // Round 3: last page has fewer seats and no cursor
        SeatPageResponse page3 = await GetPageAsync($"/api/events/{eventId}/seats?pageSize=2&after={page2.NextCursor}");
        Assert.Equal(["C-1"], Labels(page3));
        Assert.Null(page3.NextCursor);
    }

    [Fact]
    public async Task GetSeats_WithInvalidCursor_Returns400()
    {
        int eventId = await CreateEventAsync();

        HttpResponseMessage response = await _client.GetAsync($"/api/events/{eventId}/seats?after=bozuk!!");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetSeats_WhenEventNotFound_Returns404()
    {
        HttpResponseMessage response = await _client.GetAsync("/api/events/999999999/seats");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AddSeats_WithDuplicateSeat_Returns400()
    {
        int eventId = await CreateEventAsync();
        await AddSeatsAsync(eventId, new SeatRequest("A", 1, 100m));

        HttpResponseMessage response = await AddSeatsAsync(eventId, new SeatRequest("a", 1, 100m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddSeats_WhenEventNotFound_Returns404()
    {
        HttpResponseMessage response = await AddSeatsAsync(999999999, new SeatRequest("A", 1, 100m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<SeatPageResponse> GetPageAsync(string url)
    {
        HttpResponseMessage response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        SeatPageResponse? page = await response.Content.ReadFromJsonAsync<SeatPageResponse>();
        return page!;
    }

    private static string[] Labels(SeatPageResponse page)
    {
        return page.Seats.Select(s => $"{s.Row}-{s.SeatNumber}").ToArray();
    }
}

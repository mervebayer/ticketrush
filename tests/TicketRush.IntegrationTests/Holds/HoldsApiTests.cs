using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketRush.Api.Contracts.Events;
using TicketRush.Api.Contracts.Holds;
using TicketRush.Domain.Events;
using TicketRush.Infrastructure.Persistence;

namespace TicketRush.IntegrationTests.Holds;

[Collection(ApiCollection.Name)]
public class HoldsApiTests
{
    private readonly TicketRushApiFactory _factory;
    private readonly HttpClient _client;

    public HoldsApiTests(TicketRushApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private sealed record CreatedEvent(int Id);

    /// <summary>Creates an event with the given seats and returns their ids in the same order.</summary>
    private async Task<int[]> CreateSeatsAsync(params SeatRequest[] seats)
    {
        var eventRequest = new CreateEventRequest("Holds Test Concert", DateTimeOffset.UtcNow.AddDays(30), "Test Arena");
        HttpResponseMessage eventResponse = await _client.PostAsJsonAsync("/api/events", eventRequest);
        eventResponse.EnsureSuccessStatusCode();
        int eventId = (await eventResponse.Content.ReadFromJsonAsync<CreatedEvent>())!.Id;

        HttpResponseMessage seatsResponse = await _client.PostAsJsonAsync($"/api/events/{eventId}/seats", new AddSeatsRequest(seats));
        seatsResponse.EnsureSuccessStatusCode();

        SeatPageResponse page = (await _client.GetFromJsonAsync<SeatPageResponse>($"/api/events/{eventId}/seats?pageSize=100"))!;
        return [.. seats.Select(s => page.Seats.Single(p =>
            string.Equals(p.Row, s.Row, StringComparison.OrdinalIgnoreCase) && p.SeatNumber == s.SeatNumber).Id)];
    }

    private Task<HttpResponseMessage> PostHoldAsync(string? userId, params int[] seatIds)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/holds")
        {
            Content = JsonContent.Create(new CreateHoldRequest(seatIds))
        };
        if (userId is not null)
            request.Headers.Add("X-User-Id", userId);

        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Create_WithAvailableSeats_Returns201AndHoldsSeats()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m), new SeatRequest("A", 2, 100m));

        HttpResponseMessage response = await PostHoldAsync("ayse", seatIds);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        List<SeatStatus> statuses = await db.Seats.Where(s => seatIds.Contains(s.Id)).Select(s => s.Status).ToListAsync();
        Assert.All(statuses, s => Assert.Equal(SeatStatus.Held, s));
    }

    [Fact]
    public async Task Create_WhenSeatAlreadyHeld_Returns409()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));
        await PostHoldAsync("ayse", seatIds);

        HttpResponseMessage response = await PostHoldAsync("mehmet", seatIds);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithUnknownSeat_Returns404_AndHoldsNothing()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        HttpResponseMessage response = await PostHoldAsync("ayse", seatIds[0], 999999999);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        // All or nothing: the existing seat was not held, so someone else can still take it.
        HttpResponseMessage retry = await PostHoldAsync("mehmet", seatIds[0]);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }

    [Fact]
    public async Task Create_WithDuplicateSeatIds_Returns400()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        HttpResponseMessage response = await PostHoldAsync("ayse", seatIds[0], seatIds[0]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithoutUserHeader_Returns400()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        HttpResponseMessage response = await PostHoldAsync(userId: null, seatIds);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_100ConcurrentRequestsForSameSeat_ExactlyOneSucceeds()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        // 100 different users press "hold" on the same seat at the same moment.
        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(1, 100).Select(i => PostHoldAsync($"user-{i}", seatIds)));

        Dictionary<HttpStatusCode, int> byStatus = responses
            .GroupBy(r => r.StatusCode)
            .ToDictionary(g => g.Key, g => g.Count());

        Assert.Equal(1, byStatus.GetValueOrDefault(HttpStatusCode.Created));
        Assert.Equal(99, byStatus.GetValueOrDefault(HttpStatusCode.Conflict));

        // The database agrees: exactly one hold contains this seat.
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        int holdCount = await db.Holds.CountAsync(h => h.Seats.Any(hs => hs.SeatId == seatIds[0]));
        Assert.Equal(1, holdCount);
    }
}

using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using TicketRush.Api.Contracts.Events;
using TicketRush.Api.Contracts.Holds;
using TicketRush.Domain.Events;
using TicketRush.Domain.Holds;
using TicketRush.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace TicketRush.IntegrationTests.Holds;

[Collection(ApiCollection.Name)]
public class HoldsApiTests
{
    private readonly TicketRushApiFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public HoldsApiTests(TicketRushApiFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _output = output;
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

    private Task<HttpResponseMessage> PostHoldAsync(string userId, params int[] seatIds) =>
        PostHoldWithTokenAsync(TicketRushApiFactory.CreateToken(userId), seatIds);

    private Task<HttpResponseMessage> PostHoldWithTokenAsync(string? token, params int[] seatIds)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/holds")
        {
            Content = JsonContent.Create(new CreateHoldRequest(seatIds))
        };
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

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
    public async Task Create_WithoutToken_Returns401_AndHoldsNothing()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        HttpResponseMessage response = await PostHoldWithTokenAsync(token: null, seatIds);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertSeatIsStillAvailableAsync(seatIds[0]);
    }

    [Fact]
    public async Task Create_WithTamperedToken_Returns401_AndHoldsNothing()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        // Mehmet takes his own valid token and rewrites the payload to say he is Ayşe,
        // keeping the original signature. The payload is only Base64Url, so this is easy to do...
        string[] parts = TicketRushApiFactory.CreateToken("mehmet").Split('.');
        string payload = Base64UrlEncoder.Decode(parts[1]);
        Assert.Contains("\"sub\":\"mehmet\"", payload); // guard: we really are editing the sub claim
        parts[1] = Base64UrlEncoder.Encode(payload.Replace("\"sub\":\"mehmet\"", "\"sub\":\"ayse\""));
        string tamperedToken = string.Join('.', parts);

        HttpResponseMessage response = await PostHoldWithTokenAsync(tamperedToken, seatIds);

        // ...but the signature no longer matches the payload, so JwtBearer rejects it.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await AssertSeatIsStillAvailableAsync(seatIds[0]);
    }

    private async Task AssertSeatIsStillAvailableAsync(int seatId)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        SeatStatus status = await db.Seats.Where(s => s.Id == seatId).Select(s => s.Status).SingleAsync();
        Assert.Equal(SeatStatus.Available, status);
    }

    [Fact]
    public async Task Create_ConcurrentRequestsForSameSeatsInOppositeOrder_DoNotDeadlock()
    {
        // 40 seat pairs. For each pair, Ayşe asks for [a, b] while Mehmet asks for [b, a] at the same moment.
        // If seats were locked in request order, the two transactions could wait on each other (deadlock, 500).
        const int pairs = 40;
        int[] seatIds = await CreateSeatsAsync(
            [.. Enumerable.Range(1, pairs * 2).Select(n => new SeatRequest("A", n, 100m))]);

        var requests = new List<Task<HttpResponseMessage>>();
        for (int p = 0; p < pairs; p++)
        {
            int a = seatIds[p * 2], b = seatIds[p * 2 + 1];
            requests.Add(PostHoldAsync($"ayse-{p}", a, b));
            requests.Add(PostHoldAsync($"mehmet-{p}", b, a));
        }

        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage[] responses = await Task.WhenAll(requests);
        stopwatch.Stop();

        Dictionary<HttpStatusCode, int> byStatus = responses
            .GroupBy(r => r.StatusCode)
            .ToDictionary(g => g.Key, g => g.Count());
        _output.WriteLine($"Total time for {responses.Length} requests: {stopwatch.ElapsedMilliseconds} ms");
        foreach (var group in byStatus.OrderBy(g => g.Key))
            _output.WriteLine($"{(int)group.Key} {group.Key}: {group.Value}");

        string[] conflictDetails = await Task.WhenAll(responses
            .Where(r => r.StatusCode == HttpStatusCode.Conflict)
            .Select(async r => (await r.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail!));
        foreach (var group in conflictDetails.GroupBy(d => d))
            _output.WriteLine($"  409 detail \"{group.Key}\": {group.Count()}");

        // Every pair has exactly one winner and one 409 — no 500s.
        Assert.Equal(pairs, byStatus.GetValueOrDefault(HttpStatusCode.Created));
        Assert.Equal(pairs, byStatus.GetValueOrDefault(HttpStatusCode.Conflict));

        // A deadlock victim also gets 409, so the counts above cannot tell it apart from a normal conflict.
        // Every 409 must come from the domain ("seat already held"), never from a deadlock.
        Assert.DoesNotContain(conflictDetails, d => d.Contains("deadlock", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Create_10ConcurrentSingleSeatRequestsFromSameUser_ExactlyMaxSucceed()
    {
        // One user, ten different seats of one event, ten requests at the same moment (two tabs, a bot...).
        // The seats never overlap, so seat locks cannot help: only the per-user lock can keep the limit.
        const int requests = 10;
        int[] seatIds = await CreateSeatsAsync(
            [.. Enumerable.Range(1, requests).Select(n => new SeatRequest("A", n, 100m))]);
        string user = $"limit-{Guid.NewGuid():N}";

        HttpResponseMessage[] responses = await Task.WhenAll(seatIds.Select(id => PostHoldAsync(user, id)));

        Dictionary<HttpStatusCode, int> byStatus = responses
            .GroupBy(r => r.StatusCode)
            .ToDictionary(g => g.Key, g => g.Count());
        foreach (var group in byStatus.OrderBy(g => g.Key))
            _output.WriteLine($"{(int)group.Key} {group.Key}: {group.Value}");

        // Exactly, not "at most": 0 successes would also be "at most 4".
        Assert.Equal(Hold.MaxSeatsPerUserPerEvent, byStatus.GetValueOrDefault(HttpStatusCode.Created));
        Assert.Equal(requests - Hold.MaxSeatsPerUserPerEvent, byStatus.GetValueOrDefault(HttpStatusCode.Conflict));

        // The database agrees: the user holds exactly the maximum.
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        int heldSeats = await db.Holds.Where(h => h.UserId == user).SelectMany(h => h.Seats).CountAsync();
        Assert.Equal(Hold.MaxSeatsPerUserPerEvent, heldSeats);
    }

    [Fact]
    public async Task Create_WhenLimitReachedForOneEvent_OtherEventIsStillAllowed()
    {
        int[] concertA = await CreateSeatsAsync(
            [.. Enumerable.Range(1, Hold.MaxSeatsPerUserPerEvent + 1).Select(n => new SeatRequest("A", n, 100m))]);
        int[] concertB = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));
        string user = $"limit-{Guid.NewGuid():N}";

        HttpResponseMessage full = await PostHoldAsync(user, concertA[..Hold.MaxSeatsPerUserPerEvent]);
        HttpResponseMessage oneMoreSameEvent = await PostHoldAsync(user, concertA[^1]);
        HttpResponseMessage otherEvent = await PostHoldAsync(user, concertB[0]);

        Assert.Equal(HttpStatusCode.Created, full.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, oneMoreSameEvent.StatusCode);
        Assert.Equal(HttpStatusCode.Created, otherEvent.StatusCode);
    }

    [Fact]
    public async Task Create_WithSeatsFromDifferentEvents_Returns400()
    {
        int[] concertA = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));
        int[] concertB = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        HttpResponseMessage response = await PostHoldAsync("ayse", concertA[0], concertB[0]);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_100ConcurrentRequestsForSameSeat_ExactlyOneSucceeds()
    {
        int[] seatIds = await CreateSeatsAsync(new SeatRequest("A", 1, 100m));

        // 100 different users press "hold" on the same seat at the same moment.
        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(1, 100).Select(i => PostHoldAsync($"user-{i}", seatIds)));
        stopwatch.Stop();

        Dictionary<HttpStatusCode, int> byStatus = responses
            .GroupBy(r => r.StatusCode)
            .ToDictionary(g => g.Key, g => g.Count());

        // Which mechanism produced each 409? (domain rule saw Held vs. rowversion caught a stale write)
        string[] conflictDetails = await Task.WhenAll(responses
            .Where(r => r.StatusCode == HttpStatusCode.Conflict)
            .Select(async r => (await r.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail!));
        _output.WriteLine($"Total time for 100 requests: {stopwatch.ElapsedMilliseconds} ms");
        foreach (var group in byStatus.OrderBy(g => g.Key))
            _output.WriteLine($"{(int)group.Key} {group.Key}: {group.Value}");
        foreach (var group in conflictDetails.GroupBy(d => d))
            _output.WriteLine($"  409 \"{group.Key}\": {group.Count()}");

        Assert.Equal(1, byStatus.GetValueOrDefault(HttpStatusCode.Created));
        Assert.Equal(99, byStatus.GetValueOrDefault(HttpStatusCode.Conflict));

        // The database agrees: exactly one hold contains this seat.
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        int holdCount = await db.Holds.CountAsync(h => h.Seats.Any(hs => hs.SeatId == seatIds[0]));
        Assert.Equal(1, holdCount);
    }
}

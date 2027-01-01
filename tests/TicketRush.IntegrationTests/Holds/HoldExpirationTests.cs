using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TicketRush.Api.Contracts.Events;
using TicketRush.Api.Contracts.Holds;
using TicketRush.Application.Abstractions;
using TicketRush.Application.Holds;
using TicketRush.Domain.Events;
using TicketRush.Domain.Holds;
using TicketRush.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace TicketRush.IntegrationTests.Holds;

/// <summary>
/// Drives <see cref="HoldExpirationService"/> directly with a fixed clock: no timer, no waiting.
/// The hosted job itself is removed from the test host (see <see cref="TicketRushApiFactory"/>).
/// </summary>
[Collection(ApiCollection.Name)]
public class HoldExpirationTests
{
    private readonly TicketRushApiFactory _factory;
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public HoldExpirationTests(TicketRushApiFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _output = output;
    }

    private sealed record CreatedId(int Id);

    /// <summary>A clock that always says the same moment: lets a test jump 7 minutes ahead instantly.</summary>
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private async Task<int[]> CreateSeatsAsync(int count)
    {
        HttpResponseMessage eventResponse = await _client.PostAsJsonAsync("/api/events",
            new CreateEventRequest("Expiration Test Concert", DateTimeOffset.UtcNow.AddDays(30), "Test Arena"));
        eventResponse.EnsureSuccessStatusCode();
        int eventId = (await eventResponse.Content.ReadFromJsonAsync<CreatedId>())!.Id;

        SeatRequest[] seats = [.. Enumerable.Range(1, count).Select(n => new SeatRequest("A", n, 100m))];
        (await _client.PostAsJsonAsync($"/api/events/{eventId}/seats", new AddSeatsRequest(seats))).EnsureSuccessStatusCode();

        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        return await db.Seats.Where(s => s.EventId == eventId).OrderBy(s => s.SeatNumber).Select(s => s.Id).ToArrayAsync();
    }

    private Task<HttpResponseMessage> PostHoldAsync(string userId, params int[] seatIds)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/holds")
        {
            Content = JsonContent.Create(new CreateHoldRequest(seatIds))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TicketRushApiFactory.CreateToken(userId));
        return _client.SendAsync(request);
    }

    private async Task<int> CreateHoldAsync(string userId, params int[] seatIds)
    {
        HttpResponseMessage response = await PostHoldAsync(userId, seatIds);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreatedId>())!.Id;
    }

    /// <summary>
    /// What one job tour does, at the given moment: a fresh scope per batch, draining full batches.
    /// The service is built by hand only to swap in the fixed clock; everything else is the real DI graph.
    /// </summary>
    private async Task<int> RunTourAtAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        int total = 0, expired;
        do
        {
            using IServiceScope scope = _factory.Services.CreateScope();
            IServiceProvider sp = scope.ServiceProvider;
            var service = new HoldExpirationService(
                sp.GetRequiredService<IHoldRepository>(), sp.GetRequiredService<IUnitOfWork>(), new FixedTimeProvider(now));
            expired = await service.ExpireDueHoldsAsync(cancellationToken);
            total += expired;
        }
        while (expired == HoldExpirationService.BatchSize);
        return total;
    }

    private async Task<List<Hold>> GetHoldsAsync(params int[] holdIds)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        return await db.Holds.AsNoTracking().Where(h => holdIds.Contains(h.Id)).ToListAsync();
    }

    private async Task<List<SeatStatus>> GetSeatStatusesAsync(params int[] seatIds)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        return await db.Seats.Where(s => seatIds.Contains(s.Id)).Select(s => s.Status).ToListAsync();
    }

    [Fact]
    public async Task Create_UsesHoldDurationFromConfiguration()
    {
        int[] seatIds = await CreateSeatsAsync(1);

        int holdId = await CreateHoldAsync("exp-config", seatIds);

        TimeSpan configured = _factory.Services.GetRequiredService<IOptions<HoldOptions>>().Value.Duration;
        Assert.Equal(TimeSpan.FromMinutes(7), configured);   // appsettings.json, the PM's number
        Hold hold = Assert.Single(await GetHoldsAsync(holdId));
        Assert.Equal(configured, hold.ExpiresAt - hold.CreatedAt);
    }

    [Fact]
    public async Task ExpireDueHolds_AtExpiresAt_ExpiresHoldAndReleasesSeats_SoOthersCanHoldThem()
    {
        int[] seatIds = await CreateSeatsAsync(2);
        int holdId = await CreateHoldAsync("exp-merve", seatIds);
        Hold created = Assert.Single(await GetHoldsAsync(holdId));

        await RunTourAtAsync(created.ExpiresAt);

        Hold hold = Assert.Single(await GetHoldsAsync(holdId));
        Assert.Equal(HoldStatus.Expired, hold.Status);
        Assert.All(await GetSeatStatusesAsync(seatIds), s => Assert.Equal(SeatStatus.Available, s));

        HttpResponseMessage secondUser = await PostHoldAsync("exp-mehmet", seatIds);
        Assert.Equal(HttpStatusCode.Created, secondUser.StatusCode);
    }

    [Fact]
    public async Task ExpireDueHolds_JustBeforeExpiresAt_LeavesHoldAndSeatsHeld()
    {
        int[] seatIds = await CreateSeatsAsync(2);
        int holdId = await CreateHoldAsync("exp-early", seatIds);
        Hold created = Assert.Single(await GetHoldsAsync(holdId));

        await RunTourAtAsync(created.ExpiresAt.AddTicks(-1));

        Hold hold = Assert.Single(await GetHoldsAsync(holdId));
        Assert.Equal(HoldStatus.Held, hold.Status);
        Assert.All(await GetSeatStatusesAsync(seatIds), s => Assert.Equal(SeatStatus.Held, s));
    }

    [Fact]
    public async Task ExpireDueHolds_WhileAnotherInstanceHoldsABatch_SkipsItsRowsWithoutWaiting()
    {
        // Two API instances (or old + new version in a rolling deploy) run their jobs at the same moment.
        // Racing two real tours is timing luck, so freeze the race instead: instance A takes its batch and
        // keeps its transaction open; instance B runs a whole tour meanwhile.
        //   UPDLOCK + READPAST: B skips A's rows at once and expires only the rest.
        //   UPDLOCK only:       B waits for A, which never commits here, so B times out.
        //   no locks:           B also expires A's rows: the same hold handled twice.
        const int holds = 150;
        int[] seatIds = await CreateSeatsAsync(holds);
        int[] holdIds = new int[holds];
        for (int i = 0; i < holds; i++)
            holdIds[i] = await CreateHoldAsync($"exp-pair-{i}", seatIds[i]);

        DateTimeOffset now = (await GetHoldsAsync(holdIds)).Max(h => h.ExpiresAt);
        int dueBefore;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
            dueBefore = await db.Holds.CountAsync(h => h.Status == HoldStatus.Held && h.ExpiresAt <= now);
        }

        int[] lockedByA;
        int expiredByB;
        using (IServiceScope scopeA = _factory.Services.CreateScope())
        {
            IServiceProvider spA = scopeA.ServiceProvider;
            await using ITransaction transactionA = await spA.GetRequiredService<IUnitOfWork>().BeginTransactionAsync(CancellationToken.None);
            List<Hold> batchA = await spA.GetRequiredService<IHoldRepository>()
                .GetExpiredHoldsForUpdateAsync(now, HoldExpirationService.BatchSize, CancellationToken.None);
            lockedByA = [.. batchA.Select(h => h.Id)];

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            expiredByB = await RunTourAtAsync(now, timeout.Token);

            List<Hold> aRowsAfterB = await GetHoldsAsync(lockedByA);
            Assert.All(aRowsAfterB, h => Assert.Equal(HoldStatus.Held, h.Status));   // B did not touch A's rows
        }   // A gives up (rollback), like an instance that was stopped mid-tour

        int expiredByLaterTour = await RunTourAtAsync(now);

        _output.WriteLine($"Due: {dueBefore}, locked by A: {lockedByA.Length}, expired by B: {expiredByB}, later tour: {expiredByLaterTour}");
        Assert.Equal(HoldExpirationService.BatchSize, lockedByA.Length);
        Assert.Equal(dueBefore - lockedByA.Length, expiredByB);
        Assert.Equal(lockedByA.Length, expiredByLaterTour);   // A's rows were picked up, nothing twice
        Assert.All(await GetHoldsAsync(holdIds), h => Assert.Equal(HoldStatus.Expired, h.Status));
        Assert.All(await GetSeatStatusesAsync(seatIds), s => Assert.Equal(SeatStatus.Available, s));
    }

    [Fact]
    public async Task ExpireDueHolds_WhileUsersCreateHolds_NoDeadlocksAndNoErrors()
    {
        // The job locks holds, then seats; a hold request locks seats, then the user's range of Holds.
        // Opposite orders look like a deadlock recipe, so measure it: 40 expiring holds, and at the same
        // moment each owner asks for a new seat while someone else grabs the seat being released.
        // Repeated in rounds, with the tour started after the requests are in flight, so they really overlap.
        // "Other" requests that got 409 arrived while the old seat was still Held: proof of overlap.
        const int rounds = 5;
        const int users = 40;
        int overlapEvidence = 0;
        for (int round = 0; round < rounds; round++)
        {
            int[] seatIds = await CreateSeatsAsync(users * 2);
            int[] oldSeats = seatIds[..users];
            int[] newSeats = seatIds[users..];
            int[] holdIds = new int[users];
            for (int i = 0; i < users; i++)
                holdIds[i] = await CreateHoldAsync($"exp-owner-{round}-{i}", oldSeats[i]);
            // Holds created from here on start later, so they are not due yet at this moment.
            DateTimeOffset now = (await GetHoldsAsync(holdIds)).Max(h => h.ExpiresAt);

            var ownerRequests = new List<Task<HttpResponseMessage>>();
            var otherRequests = new List<Task<HttpResponseMessage>>();
            for (int i = 0; i < users; i++)
            {
                ownerRequests.Add(PostHoldAsync($"exp-owner-{round}-{i}", newSeats[i]));
                otherRequests.Add(PostHoldAsync($"exp-other-{round}-{i}", oldSeats[i]));
            }
            Task<int> tour = Task.Run(() => RunTourAtAsync(now));

            HttpResponseMessage[] owners = await Task.WhenAll(ownerRequests);
            HttpResponseMessage[] others = await Task.WhenAll(otherRequests);
            int expired = await tour;   // a deadlock victim here would throw SqlException 1205

            HttpResponseMessage[] all = [.. owners, .. others];
            string[] conflictDetails = await Task.WhenAll(all
                .Where(r => r.StatusCode == HttpStatusCode.Conflict)
                .Select(async r => (await r.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail!));
            int othersConflicted = others.Count(r => r.StatusCode == HttpStatusCode.Conflict);
            overlapEvidence += othersConflicted;
            _output.WriteLine($"Round {round}: tour expired {expired}; others 201: {users - othersConflicted}, 409: {othersConflicted}");

            Assert.All(all, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
            Assert.DoesNotContain(conflictDetails, d => d.Contains("deadlock", StringComparison.OrdinalIgnoreCase));
            // Owners held 1 seat, so one more (1 + 1 <= 4) must succeed whether or not the old hold expired yet.
            Assert.All(owners, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
            Assert.All(await GetHoldsAsync(holdIds), h => Assert.Equal(HoldStatus.Expired, h.Status));
        }
        _output.WriteLine($"Requests that raced the tour (409 on a seat still being released): {overlapEvidence}");
    }
}

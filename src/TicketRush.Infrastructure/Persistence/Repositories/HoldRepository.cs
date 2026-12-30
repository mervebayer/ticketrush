using Microsoft.EntityFrameworkCore;
using TicketRush.Application.Holds;
using TicketRush.Domain.Events;
using TicketRush.Domain.Holds;

namespace TicketRush.Infrastructure.Persistence.Repositories;

public class HoldRepository : IHoldRepository
{
    private readonly TicketRushDbContext _db;

    public HoldRepository(TicketRushDbContext db)
    {
        _db = db;
    }

    public void Add(Hold hold)
    {
        _db.Holds.Add(hold);
    }

    public async Task<List<Seat>> GetSeatsAsync(IReadOnlyCollection<int> seatIds, CancellationToken ct)
    {
        return await _db.Seats.Where(s => seatIds.Contains(s.Id)).ToListAsync(ct);
    }

    public async Task<List<Seat>> GetSeatsForUpdateAsync(IReadOnlyCollection<int> seatIds, CancellationToken ct)
    {
        return await _db.Seats.FromSql($"SELECT * FROM Seats WITH (UPDLOCK, ROWLOCK)")
         .Where(s => seatIds.Contains(s.Id))
         .OrderBy(s => s.Id)  // lock seats in a consistent (ascending Id) order to prevent deadlocks
         .ToListAsync(ct);
    }

    public async Task<int> CountUserSeatsForEventForUpdateAsync(string userId, int eventId, CancellationToken ct)
    {
         // 1) Lock the user. Holds ALONE, filtered by UserId, so SQL Server seeks IX_Holds_UserId and puts the
        //    range lock on this user's key range (also blocks a NEW hold for this user, even if they have none).
        //    Inside a join the optimizer may never read Holds by UserId, and then no user lock is taken at all.
        await _db.Database.ExecuteSqlAsync($"""
            DECLARE @ignored int;
            SELECT @ignored = COUNT(*) FROM Holds WITH (UPDLOCK, HOLDLOCK) WHERE UserId = {userId};
            """, ct);

        // 2) Count in a separate statement: under RCSI its snapshot is taken now, after we got the lock and
        //    after the previous request for this user committed, so no lock hints are needed here.
        string held = nameof(HoldStatus.Held);
        string confirmed = nameof(HoldStatus.Confirmed);
        return await _db.Database.SqlQuery<int>($"""
            SELECT COUNT(*) AS Value
            FROM Holds h
            JOIN HoldSeats hs ON hs.HoldId = h.Id
            JOIN Seats s ON s.Id = hs.SeatId
            WHERE h.UserId = {userId}
              AND h.Status IN ({held}, {confirmed})
              AND s.EventId = {eventId}
            """).SingleAsync(ct);
    }

}
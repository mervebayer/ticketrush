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

}
using Microsoft.EntityFrameworkCore;
using TicketRush.Application.Events;
using TicketRush.Domain.Events;

namespace TicketRush.Infrastructure.Persistence.Queries;

internal class EventQueries : IEventQueries
{
    private readonly TicketRushDbContext _db;

    public EventQueries(TicketRushDbContext db)
    {
        _db = db;
    }

    public Task<EventDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return _db.Events
         .AsNoTracking()
         .Where(e => e.Id == id)
         .Select(e => new EventDetails(e.Id, e.Name, e.StartAt, e.Location))
         .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<SeatPage?> GetSeatsAsync(int eventId, SeatCursor? after, int pageSize, CancellationToken cancellationToken)
    {
        bool eventExists = await _db.Events
            .AnyAsync(e => e.Id == eventId, cancellationToken);

        if (!eventExists)
            return null;

        IQueryable<Seat> query = _db.Seats
            .AsNoTracking()
            .Where(s => s.EventId == eventId);

        if (after is not null)
        {
            query = query.Where(s =>
                string.Compare(s.Row, after.Row) > 0 ||
                (s.Row == after.Row && s.SeatNumber > after.SeatNumber));
        }

        var seats = await query
            .OrderBy(s => s.Row)
            .ThenBy(s => s.SeatNumber)
            .Take(pageSize + 1)
            .Select(s => new SeatListItem(s.Id, s.Row, s.SeatNumber, s.Price))
            .ToListAsync(cancellationToken);

        SeatCursor? nextCursor = null;

        if (seats.Count > pageSize)
        {
            seats.RemoveAt(seats.Count - 1);
            SeatListItem lastSeat = seats[^1];
            nextCursor = new SeatCursor(lastSeat.Row, lastSeat.SeatNumber);
        }

        return new SeatPage(seats, nextCursor);
    }
}

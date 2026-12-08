using Microsoft.EntityFrameworkCore;
using TicketRush.Application.Events;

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
}

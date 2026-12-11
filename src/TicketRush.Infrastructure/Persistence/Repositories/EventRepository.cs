using Microsoft.EntityFrameworkCore;
using TicketRush.Application.Events;
using TicketRush.Domain.Events;

namespace TicketRush.Infrastructure.Persistence.Repositories;

internal class EventRepository : IEventRepository
{
    private readonly TicketRushDbContext _db;

    public EventRepository(TicketRushDbContext db)
    {
        _db = db;
    }

    public void Add(Event @event)
    {
        _db.Events.Add(@event);
    }

    public Task<Event?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        return _db.Events
            .Include(e => e.Seats)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }
}

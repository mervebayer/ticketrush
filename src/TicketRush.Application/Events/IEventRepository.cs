using TicketRush.Domain.Events;

namespace TicketRush.Application.Events;

public interface IEventRepository
{
    void Add(Event @event);
    Task<Event?> GetByIdAsync(int id, CancellationToken cancellationToken);
}

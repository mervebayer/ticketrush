namespace TicketRush.Application.Events;

public interface IEventQueries
{
    Task<EventDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken);
}

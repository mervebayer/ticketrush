namespace TicketRush.Application.Events;

public interface IEventQueries
{
    Task<EventDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken);
    Task<SeatPage?> GetSeatsAsync(int eventId, SeatCursor? after, int pageSize, CancellationToken cancellationToken);
}

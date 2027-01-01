using TicketRush.Domain.Events;
using TicketRush.Domain.Holds;

namespace TicketRush.Application.Holds;

public interface IHoldRepository
{
    Task<List<Seat>> GetSeatsAsync(IReadOnlyCollection<int> seatIds, CancellationToken ct);
    void Add(Hold hold);
    Task<List<Seat>> GetSeatsForUpdateAsync(IReadOnlyCollection<int> seatIds, CancellationToken ct);
    Task<int> CountUserSeatsForEventForUpdateAsync(string userId, int eventId, CancellationToken ct);
    Task<List<Hold>> GetExpiredHoldsForUpdateAsync(DateTimeOffset now, int batchSize, CancellationToken ct);
}

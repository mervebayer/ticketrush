using TicketRush.Application.Abstractions;
using TicketRush.Domain.Holds;

namespace TicketRush.Application.Holds;

public class HoldExpirationService
{
    public const int BatchSize = 100;

    private readonly IHoldRepository _holdRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public HoldExpirationService(IHoldRepository holdRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _holdRepository = holdRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }
    public async Task<int> ExpireDueHoldsAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        await using ITransaction transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        List<Hold> holds = await _holdRepository.GetExpiredHoldsForUpdateAsync(now, BatchSize, cancellationToken);
        if (holds.Count == 0)
        {
            return 0;
        }
        // Collect all seat IDs from the holds to lock them for update  to array

        int[] seatIds = [.. holds.SelectMany(h => h.Seats).Select(s => s.SeatId)];
        var seats = await _holdRepository.GetSeatsForUpdateAsync(seatIds, cancellationToken);

        foreach (var hold in holds)
        {
            hold.Expire(now);
        }
        foreach (var seat in seats)
        {
            seat.Release();
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return holds.Count;
    }
}

using TicketRush.Application.Abstractions;
using TicketRush.Domain.Holds;

namespace TicketRush.Application.Holds;

public class HoldService
{
    private readonly IHoldRepository _holdRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public HoldService(IHoldRepository holdRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _holdRepository = holdRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<int?> CreateAsync(string userId, IReadOnlyCollection<int> seatIds, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        var hold = new Hold(userId, seatIds, now);
        var seats = await _holdRepository.GetSeatsAsync(seatIds, cancellationToken);
        if (seats.Count != seatIds.Count)
        {
            return null;
        }
        foreach (var seat in seats)
        {
            seat.Hold();
        }
        _holdRepository.Add(hold);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return hold.Id;
    }
}

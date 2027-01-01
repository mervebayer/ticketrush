using TicketRush.Application.Abstractions;
using TicketRush.Domain;
using TicketRush.Domain.Holds;
using Microsoft.Extensions.Options;

namespace TicketRush.Application.Holds;

public class HoldService
{
    private readonly IHoldRepository _holdRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly HoldOptions _options;
    public HoldService(IHoldRepository holdRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider, IOptions<HoldOptions> options)
    {
        _holdRepository = holdRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _options = options.Value;

    }

    public async Task<int?> CreateAsync(string userId, IReadOnlyCollection<int> seatIds, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        var hold = new Hold(userId, seatIds, now, _options.Duration);

        await using ITransaction transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);
        var seats = await _holdRepository.GetSeatsForUpdateAsync(seatIds, cancellationToken);
        if (seats.Count != seatIds.Count)
        {
            return null;
        }
        // The limit is per event, so a hold must not mix events (like a cart for one concert): 400.
        int eventId = seats[0].EventId;
        if (seats.Any(s => s.EventId != eventId))
        {
            throw new DomainException("All seats in a hold must belong to the same event.");
        }

        // Lock order for every request: seats first (ascending Id, above), then the user (here).
        // The same order everywhere means two requests can never wait on each other in a cycle.
        int alreadyHeld = await _holdRepository.CountUserSeatsForEventForUpdateAsync(userId, eventId, cancellationToken);
        if (alreadyHeld + seats.Count > Hold.MaxSeatsPerUserPerEvent)
        {
            throw new ConflictException(
                $"You already have {alreadyHeld} seat(s) for this event; at most {Hold.MaxSeatsPerUserPerEvent} are allowed.");
        }

        foreach (var seat in seats)
        {
            seat.Hold();
        }
        _holdRepository.Add(hold);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return hold.Id;
    }
}

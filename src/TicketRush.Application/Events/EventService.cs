using TicketRush.Application.Abstractions;
using TicketRush.Domain.Events;

namespace TicketRush.Application.Events;

public class EventService
{
    private readonly IEventRepository _eventRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EventService(IEventRepository eventRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _eventRepository = eventRepository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<int> CreateAsync(string name, DateTimeOffset startDate, string location, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        var @event = new Event(name, startDate, location, now);
        _eventRepository.Add(@event);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return @event.Id;
    }
}

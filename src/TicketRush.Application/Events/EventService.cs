using TicketRush.Application.Abstractions;
using TicketRush.Domain.Events;

namespace TicketRush.Application.Events;

public class EventService
{
    private readonly IEventRepository _eventRepository;
    private readonly IEventQueries _eventQueries;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public EventService(IEventRepository eventRepository, IEventQueries eventQueries, IUnitOfWork unitOfWork, TimeProvider timeProvider)
    {
        _eventRepository = eventRepository;
        _eventQueries = eventQueries;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<int> CreateAsync(string name, DateTimeOffset startAt, string location, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        var @event = new Event(name, startAt, location, now);
        _eventRepository.Add(@event);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return @event.Id;
    }

    public Task<EventDetails?> GetDetailsAsync(int id, CancellationToken cancellationToken)
    {
        return _eventQueries.GetDetailsAsync(id, cancellationToken);
    }

    public async Task<bool> AddSeatsAsync(int eventId, IReadOnlyList<NewSeat> seats, CancellationToken cancellationToken)
    {
        Event? @event = await _eventRepository.GetByIdAsync(eventId, cancellationToken);
        if (@event is null) return false;

        foreach (var seat in seats)
            @event.AddSeat(seat.SeatNumber, seat.Row, seat.Price);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<SeatPage?> GetSeatsAsync(int eventId, SeatCursor? after, int pageSize, CancellationToken cancellationToken)
    {
        return _eventQueries.GetSeatsAsync(eventId, after, pageSize, cancellationToken);
    }

}

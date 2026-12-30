namespace TicketRush.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
    Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken);
}

using Microsoft.EntityFrameworkCore.Storage;
using TicketRush.Application.Abstractions;

namespace TicketRush.Infrastructure.Persistence;

/// <summary>
/// Adapts EF Core's transaction to the Application layer's <see cref="ITransaction"/>,
/// so Application code never depends on EF types.
/// </summary>
internal sealed class EfTransaction : ITransaction
{
    private readonly IDbContextTransaction _transaction;

    public EfTransaction(IDbContextTransaction transaction)
    {
        _transaction = transaction;
    }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        return _transaction.CommitAsync(cancellationToken);
    }

    // Disposing without a commit rolls the transaction back and releases its locks.
    public ValueTask DisposeAsync()
    {
        return _transaction.DisposeAsync();
    }
}

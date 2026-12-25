using Microsoft.EntityFrameworkCore;
using TicketRush.Application.Abstractions;
using TicketRush.Domain.Events;
using TicketRush.Domain.Holds;

namespace TicketRush.Infrastructure.Persistence;

public class TicketRushDbContext : DbContext, IUnitOfWork
{
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Hold> Holds => Set<Hold>();

    public TicketRushDbContext(DbContextOptions<TicketRushDbContext> options) : base(options)
    {
    }
    public async Task<ITransaction> BeginTransactionAsync(CancellationToken cancellationToken)
    {
        return new EfTransaction(await Database.BeginTransactionAsync(cancellationToken));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TicketRushDbContext).Assembly);
    }

}

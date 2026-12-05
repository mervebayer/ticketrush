using Microsoft.EntityFrameworkCore;
using TicketRush.Application.Abstractions;
using TicketRush.Domain.Events;

namespace TicketRush.Infrastructure.Persistence;

public class TicketRushDbContext : DbContext, IUnitOfWork
{
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Seat> Seats => Set<Seat>();

    public TicketRushDbContext(DbContextOptions<TicketRushDbContext> options) : base(options)
    {
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TicketRushDbContext).Assembly);
    }

}

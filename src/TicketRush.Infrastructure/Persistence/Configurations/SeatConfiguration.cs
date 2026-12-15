using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketRush.Domain.Events;

namespace TicketRush.Infrastructure.Persistence.Configurations;

public class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.Property(s => s.Price).HasPrecision(18, 2);
        builder.Property(s => s.Version).IsRowVersion();
        builder.Property(s => s.Row).HasMaxLength(10);
        builder.HasIndex(s => new { s.EventId, s.Row, s.SeatNumber }).IsUnique();
        builder.Property(s => s.Status)
            .HasConversion<string>()
            .HasMaxLength(20);
    }
}

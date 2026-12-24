using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketRush.Domain.Events;
using TicketRush.Domain.Holds;

namespace TicketRush.Infrastructure.Persistence.Configurations;

public class HoldSeatConfiguration : IEntityTypeConfiguration<HoldSeat>
{
    public void Configure(EntityTypeBuilder<HoldSeat> builder)
    {
        builder.ToTable("HoldSeats");
        builder.HasKey(hs => new { hs.HoldId, hs.SeatId });
        builder.HasOne<Seat>()
            .WithMany()
            .HasForeignKey(hs => hs.SeatId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

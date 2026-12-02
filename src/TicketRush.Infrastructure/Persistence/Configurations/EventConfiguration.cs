using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketRush.Domain.Events;

namespace TicketRush.Infrastructure.Persistence.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.Property(e => e.Name).HasMaxLength(100);
        builder.Property(e => e.Location).HasMaxLength(200);
        builder.HasMany(e => e.Seats)
               .WithOne()
               .HasForeignKey(s => s.EventId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(e => e.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
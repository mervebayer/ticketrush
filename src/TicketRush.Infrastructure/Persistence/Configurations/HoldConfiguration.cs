using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketRush.Domain.Holds;

namespace TicketRush.Infrastructure.Persistence.Configurations;

public class HoldConfiguration : IEntityTypeConfiguration<Hold>
{
    public void Configure(EntityTypeBuilder<Hold> builder)
    {
        builder.Property(h => h.UserId).IsRequired().HasMaxLength(100);
        builder.HasIndex(h => h.UserId);
        builder.HasIndex(h => new { h.Status, h.ExpiresAt });
        builder.Property(h => h.Status)
            .HasConversion<string>()
            .HasMaxLength(20);
        builder.Property(h => h.CreatedAt).IsRequired();
        builder.Property(h => h.ExpiresAt).IsRequired();
        builder.HasMany(h => h.Seats)
            .WithOne()
            .HasForeignKey(hs => hs.HoldId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(h => h.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

}

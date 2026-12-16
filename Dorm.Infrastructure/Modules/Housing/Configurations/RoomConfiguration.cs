using Dorm.Infrastructure.Modules.Housing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Housing.Configurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> b)
    {
        b.ToTable("Rooms", t =>
        {
            t.HasCheckConstraint("ck_room_capacity", "\"Capacity\" >= 1");
            t.HasCheckConstraint("ck_room_rent", "\"MonthlyRentPerPerson\" > 0");
        });
        b.Property(x => x.RoomNumber).HasMaxLength(20).IsRequired();
        b.Property(x => x.MonthlyRentPerPerson).HasColumnType("numeric(18,0)");
        b.HasIndex(x => new { x.BuildingId, x.RoomNumber }).IsUnique();
        b.HasOne(x => x.Building).WithMany(x => x.Rooms)
            .HasForeignKey(x => x.BuildingId).OnDelete(DeleteBehavior.Restrict);
    }
}

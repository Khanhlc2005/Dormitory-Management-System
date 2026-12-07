using Dorm.Infrastructure.Modules.Housing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Housing.Configurations;

public class BedConfiguration : IEntityTypeConfiguration<Bed>
{
    public void Configure(EntityTypeBuilder<Bed> b)
    {
        b.ToTable("Beds");
        b.Property(x => x.BedCode).HasMaxLength(20).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => new { x.RoomId, x.BedCode }).IsUnique();
        b.HasOne(x => x.Room).WithMany(x => x.Beds)
            .HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
    }
}

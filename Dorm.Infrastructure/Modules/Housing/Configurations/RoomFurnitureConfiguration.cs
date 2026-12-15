using Dorm.Infrastructure.Modules.Housing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Housing.Configurations;

public class RoomFurnitureConfiguration : IEntityTypeConfiguration<RoomFurniture>
{
    /// <summary>Unique (RoomId, lower(Name), Status): EF khong mo ta duoc bieu thuc lower(), nam trong migration.</summary>
    public const string UniqueIndexName = "ux_room_furniture_room_name_status";

    public void Configure(EntityTypeBuilder<RoomFurniture> b)
    {
        b.ToTable("RoomFurniture", t =>
        {
            t.HasCheckConstraint("ck_room_furniture_quantity", "\"Quantity\" BETWEEN 1 AND 999");
            t.HasCheckConstraint("ck_room_furniture_status", "\"Status\" IN ('Available', 'Broken')");
        });
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(x => x.RoomId);
        b.HasOne(x => x.Room).WithMany(x => x.Furniture)
            .HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Cascade);
    }
}

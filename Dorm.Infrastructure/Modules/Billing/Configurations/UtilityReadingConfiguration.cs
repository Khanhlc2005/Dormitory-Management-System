using Dorm.Infrastructure.Modules.Billing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Billing.Configurations;

public class UtilityReadingConfiguration : IEntityTypeConfiguration<UtilityReading>
{
    public void Configure(EntityTypeBuilder<UtilityReading> b)
    {
        b.ToTable("UtilityReadings", t =>
        {
            // BR-20: Current >= Previous >= 0 (kiem them o client va server)
            t.HasCheckConstraint("ck_reading_values", "\"PreviousReading\" >= 0 AND \"CurrentReading\" >= \"PreviousReading\"");
            t.HasCheckConstraint("ck_reading_month_first_day", "EXTRACT(DAY FROM \"Month\") = 1");
        });
        b.Property(x => x.Month).HasColumnType("date");
        b.Property(x => x.ReadingDate).HasColumnType("date");
        b.Property(x => x.UtilityType).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.Source).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.PreviousReading).HasColumnType("numeric(12,2)");
        b.Property(x => x.CurrentReading).HasColumnType("numeric(12,2)");
        b.Property(x => x.Consumption).HasColumnType("numeric(12,2)")
            .HasComputedColumnSql("\"CurrentReading\" - \"PreviousReading\"", stored: true);
        // BR-19
        b.HasIndex(x => new { x.RoomId, x.Month, x.UtilityType }).IsUnique();
        b.HasIndex(x => x.Month);
        b.HasOne(x => x.Room).WithMany().HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Tariff).WithMany().HasForeignKey(x => x.TariffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Reader).WithMany().HasForeignKey(x => x.ReaderId).OnDelete(DeleteBehavior.Restrict);
    }
}

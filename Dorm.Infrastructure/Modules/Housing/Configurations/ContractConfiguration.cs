using Dorm.Infrastructure.Modules.Housing.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Housing.Configurations;

public class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> b)
    {
        // BR-15: terminate dung ngay StartDate cho EndDate = StartDate. Exclusion constraint chong trung cu dan
        // (BR-12) EF khong mo ta duoc, nam trong migration M1_ContractNoOverlap. BR-11 theo Capacity khong co
        // constraint, chi co khoa dong Room (D-99).
        b.ToTable("Contracts", t => t.HasCheckConstraint("ck_contract_dates",
            "\"EndDate\" > \"StartDate\" OR (\"Status\" = 'Terminated' AND \"EndDate\" = \"StartDate\")"));
        b.Property(x => x.StartDate).HasColumnType("date");
        b.Property(x => x.EndDate).HasColumnType("date");
        b.Property(x => x.TerminatedAt).HasColumnType("date");
        b.Property(x => x.MonthlyRent).HasColumnType("numeric(18,0)");
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(x => x.TerminationReason).HasMaxLength(1000);
        b.HasIndex(x => new { x.RoomId, x.StartDate, x.EndDate });
        b.HasIndex(x => new { x.ResidentId, x.StartDate, x.EndDate });
        b.HasOne(x => x.Room).WithMany(x => x.Contracts)
            .HasForeignKey(x => x.RoomId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Resident).WithMany(x => x.Contracts)
            .HasForeignKey(x => x.ResidentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Bed).WithMany(x => x.Contracts)
            .HasForeignKey(x => x.BedId).OnDelete(DeleteBehavior.Restrict);
    }
}

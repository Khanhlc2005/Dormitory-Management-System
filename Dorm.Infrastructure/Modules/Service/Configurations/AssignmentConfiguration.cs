using Dorm.Infrastructure.Modules.Service.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Service.Configurations;

public class AssignmentConfiguration : IEntityTypeConfiguration<Assignment>
{
    public void Configure(EntityTypeBuilder<Assignment> b)
    {
        b.ToTable("Assignments");
        b.Property(x => x.Note).HasMaxLength(500);

        // Moi request chi co toi da 1 dong IsCurrent = true (muc 5 & BR-38).
        b.HasIndex(x => x.RequestId)
            .IsUnique()
            .HasFilter("\"IsCurrent\" = true")
            .HasDatabaseName("ix_assignments_request_current");

        b.HasIndex(x => new { x.StaffId, x.IsCurrent });

        b.HasOne(x => x.Request).WithMany(r => r.Assignments)
            .HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Staff).WithMany()
            .HasForeignKey(x => x.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.AssignedByUser).WithMany()
            .HasForeignKey(x => x.AssignedBy).OnDelete(DeleteBehavior.Restrict);
    }
}

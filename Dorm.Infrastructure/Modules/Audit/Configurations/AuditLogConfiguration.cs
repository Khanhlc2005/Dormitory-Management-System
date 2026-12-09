using Dorm.Infrastructure.Modules.Audit.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Dorm.Infrastructure.Modules.Audit.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> b)
    {
        b.ToTable("AuditLogs");
        b.Property(x => x.Action).HasMaxLength(30).IsRequired();
        b.Property(x => x.EntityName).HasMaxLength(50).IsRequired();
        b.Property(x => x.EntityKey).HasMaxLength(50);
        b.Property(x => x.Detail).HasMaxLength(1000);
        b.HasIndex(x => new { x.EntityName, x.EntityKey });
        b.HasIndex(x => x.CreatedAt);
    }
}

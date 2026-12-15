using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Billing.Entities;
using Dorm.Infrastructure.Modules.Housing.Entities;
using Dorm.Infrastructure.Modules.Service.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Dorm.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, AppRole, int>(options)
{
    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<Bed> Beds => Set<Bed>();
    public DbSet<RoomFurniture> RoomFurniture => Set<RoomFurniture>();
    public DbSet<Resident> Residents => Set<Resident>();
    public DbSet<Contract> Contracts => Set<Contract>();

    // Billing (M2)
    public DbSet<Tariff> Tariffs => Set<Tariff>();
    public DbSet<UtilityReading> UtilityReadings => Set<UtilityReading>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<Payment> Payments => Set<Payment>();

    // Module Service & Insight (M3)
    public DbSet<MaintenanceRequest> MaintenanceRequests => Set<MaintenanceRequest>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<RequestStatusHistory> RequestStatusHistories => Set<RequestStatusHistory>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    // Giu StampTimestamps trong AppDbContext de cac context tao ngoai DI (test, design-time)
    // van luon co CreatedAt/UpdatedAt; AuditSaveChangesInterceptor chi xu ly ghi AuditLog.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampTimestamps();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampTimestamps();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void StampTimestamps()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            switch (entry.Entity)
            {
                case BaseEntity e:
                    if (entry.State == EntityState.Added && e.CreatedAt == default) e.CreatedAt = now;
                    e.UpdatedAt = now;
                    break;
                case AppUser u:
                    if (entry.State == EntityState.Added && u.CreatedAt == default) u.CreatedAt = now;
                    u.UpdatedAt = now;
                    break;
            }
        }
    }
}

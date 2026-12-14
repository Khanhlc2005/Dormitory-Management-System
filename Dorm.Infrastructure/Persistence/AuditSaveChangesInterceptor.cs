using System.Text.Json;
using Dorm.Infrastructure.Common;
using Dorm.Infrastructure.Modules.Access;
using Dorm.Infrastructure.Modules.Service.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Dorm.Infrastructure.Persistence;

/// <summary>
/// Interceptor chuyen trach ghi AuditLog (BR-41).
/// Viec dong dau CreatedAt/UpdatedAt duoc giu trong AppDbContext de an toan ca khi tao context ngoai DI.
/// Khi co entity Added can cho PK tu sinh ma caller chua mo transaction, interceptor tu mo transaction
/// bao boc de du lieu chinh va AuditLog luon atomic (BR-41).
/// </summary>
public sealed class AuditSaveChangesInterceptor(
    ICurrentUserAccessor? currentUser = null,
    TimeProvider? timeProvider = null) : SaveChangesInterceptor
{
    private static readonly string[] SensitiveKeywords =
    [
        "password", "token", "secret", "hash", "securitystamp", "concurrencystamp"
    ];

    private static readonly HashSet<string> IgnoredTimestampProps =
    [
        nameof(BaseEntity.CreatedAt),
        nameof(BaseEntity.UpdatedAt)
    ];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false
    };

    private readonly List<PendingAudit> _pendingAudits = [];
    private IDbContextTransaction? _ownedTransaction;
    private bool _isSavingPendingAudits;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null && !_isSavingPendingAudits)
        {
            PrepareAudits(eventData.Context);
            if (_pendingAudits.Count > 0 && eventData.Context.Database.CurrentTransaction is null)
            {
                _ownedTransaction = eventData.Context.Database.BeginTransaction();
            }
        }

        return base.SavingChanges(eventData, result);
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null && !_isSavingPendingAudits)
        {
            PrepareAudits(eventData.Context);
            if (_pendingAudits.Count > 0 && eventData.Context.Database.CurrentTransaction is null)
            {
                _ownedTransaction = await eventData.Context.Database.BeginTransactionAsync(cancellationToken);
            }
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (eventData.Context is not null && !_isSavingPendingAudits && _pendingAudits.Count > 0)
        {
            SavePendingAudits(eventData.Context);
        }

        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null && !_isSavingPendingAudits && _pendingAudits.Count > 0)
        {
            await SavePendingAuditsAsync(eventData.Context, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        _pendingAudits.Clear();
        RollbackOwnedTransaction();
        base.SaveChangesFailed(eventData);
    }

    public override async Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _pendingAudits.Clear();
        await RollbackOwnedTransactionAsync(cancellationToken);
        await base.SaveChangesFailedAsync(eventData, cancellationToken);
    }

    private void PrepareAudits(DbContext context)
    {
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;
        var immediateLogs = new List<AuditLog>();
        _pendingAudits.Clear();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is AuditLog)
            {
                if (entry.State is EntityState.Modified or EntityState.Deleted)
                    throw new InvalidOperationException("BR-41: AuditLog is append-only and cannot be modified or deleted.");
                continue;
            }

            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            if (!IsAuditableEntity(entry.Entity))
                continue;

            var entityName = entry.Entity.GetType().Name;
            var defaultAction = entry.State switch
            {
                EntityState.Added => "Create",
                EntityState.Modified => "Update",
                EntityState.Deleted => "Delete",
                _ => "Unknown"
            };
            var action = !string.IsNullOrWhiteSpace(currentUser?.CurrentAction)
                ? currentUser.CurrentAction!
                : defaultAction;

            var (oldValues, newValues) = ExtractValues(entry);
            if (entry.State == EntityState.Modified && oldValues is null && newValues is null)
                continue;

            var hasTempKey = entry.Properties.Any(p => p.Metadata.IsPrimaryKey() && p.IsTemporary);
            if (hasTempKey)
            {
                _pendingAudits.Add(new PendingAudit(
                    entry,
                    entityName,
                    action,
                    oldValues,
                    newValues,
                    now,
                    currentUser?.UserId,
                    currentUser?.IpAddress));
            }
            else
            {
                immediateLogs.Add(new AuditLog
                {
                    UserId = currentUser?.UserId,
                    Action = action,
                    EntityName = entityName,
                    EntityId = GetPrimaryKeyString(entry),
                    OldValues = oldValues,
                    NewValues = newValues,
                    Timestamp = now,
                    IpAddress = currentUser?.IpAddress,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
        }

        if (immediateLogs.Count > 0)
        {
            context.Set<AuditLog>().AddRange(immediateLogs);
        }
    }

    private void SavePendingAudits(DbContext context)
    {
        var logs = BuildLogsFromPending();
        _pendingAudits.Clear();

        _isSavingPendingAudits = true;
        try
        {
            if (logs.Count > 0)
            {
                context.Set<AuditLog>().AddRange(logs);
                context.SaveChanges();
            }

            CommitOwnedTransaction();
        }
        catch
        {
            RollbackOwnedTransaction();
            throw;
        }
        finally
        {
            _isSavingPendingAudits = false;
        }
    }

    private async Task SavePendingAuditsAsync(DbContext context, CancellationToken ct)
    {
        var logs = BuildLogsFromPending();
        _pendingAudits.Clear();

        _isSavingPendingAudits = true;
        try
        {
            if (logs.Count > 0)
            {
                context.Set<AuditLog>().AddRange(logs);
                await context.SaveChangesAsync(ct);
            }

            await CommitOwnedTransactionAsync(ct);
        }
        catch
        {
            await RollbackOwnedTransactionAsync(ct);
            throw;
        }
        finally
        {
            _isSavingPendingAudits = false;
        }
    }

    private void CommitOwnedTransaction()
    {
        if (_ownedTransaction is null) return;
        try { _ownedTransaction.Commit(); }
        finally { _ownedTransaction.Dispose(); _ownedTransaction = null; }
    }

    private async Task CommitOwnedTransactionAsync(CancellationToken ct)
    {
        if (_ownedTransaction is null) return;
        try { await _ownedTransaction.CommitAsync(ct); }
        finally { await _ownedTransaction.DisposeAsync(); _ownedTransaction = null; }
    }

    private void RollbackOwnedTransaction()
    {
        if (_ownedTransaction is null) return;
        try { _ownedTransaction.Rollback(); }
        finally { _ownedTransaction.Dispose(); _ownedTransaction = null; }
    }

    private async Task RollbackOwnedTransactionAsync(CancellationToken ct)
    {
        if (_ownedTransaction is null) return;
        try { await _ownedTransaction.RollbackAsync(ct); }
        finally { await _ownedTransaction.DisposeAsync(); _ownedTransaction = null; }
    }

    private List<AuditLog> BuildLogsFromPending()
    {
        var logs = new List<AuditLog>(_pendingAudits.Count);
        foreach (var p in _pendingAudits)
        {
            logs.Add(new AuditLog
            {
                UserId = p.UserId,
                Action = p.Action,
                EntityName = p.EntityName,
                EntityId = GetPrimaryKeyString(p.Entry),
                OldValues = p.OldValues,
                NewValues = p.NewValues,
                Timestamp = p.Timestamp,
                IpAddress = p.IpAddress,
                CreatedAt = p.Timestamp,
                UpdatedAt = p.Timestamp,
            });
        }

        return logs;
    }

    private static bool IsAuditableEntity(object entity) =>
        entity is BaseEntity or AppUser;

    private static bool IsSensitiveProperty(string name) =>
        SensitiveKeywords.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase));

    private static string GetPrimaryKeyString(EntityEntry entry)
    {
        var pkValues = entry.Properties
            .Where(p => p.Metadata.IsPrimaryKey())
            .Select(p => p.CurrentValue?.ToString() ?? string.Empty);
        return string.Join(",", pkValues);
    }

    private static (string? OldJson, string? NewJson) ExtractValues(EntityEntry entry)
    {
        var oldDict = new Dictionary<string, object?>();
        var newDict = new Dictionary<string, object?>();

        foreach (var prop in entry.Properties)
        {
            var name = prop.Metadata.Name;
            if (IsSensitiveProperty(name)) continue;
            if (prop.Metadata.IsPrimaryKey() && entry.State == EntityState.Added && prop.IsTemporary) continue;

            switch (entry.State)
            {
                case EntityState.Added:
                    if (!IgnoredTimestampProps.Contains(name))
                        newDict[name] = NormalizeValue(prop.CurrentValue);
                    break;

                case EntityState.Deleted:
                    if (!IgnoredTimestampProps.Contains(name))
                        oldDict[name] = NormalizeValue(prop.OriginalValue);
                    break;

                case EntityState.Modified:
                    if (IgnoredTimestampProps.Contains(name)) continue;
                    if (!prop.IsModified) continue;
                    if (Equals(prop.OriginalValue, prop.CurrentValue)) continue;
                    oldDict[name] = NormalizeValue(prop.OriginalValue);
                    newDict[name] = NormalizeValue(prop.CurrentValue);
                    break;
            }
        }

        var oldJson = oldDict.Count > 0 ? JsonSerializer.Serialize(oldDict, JsonOptions) : null;
        var newJson = newDict.Count > 0 ? JsonSerializer.Serialize(newDict, JsonOptions) : null;
        return (oldJson, newJson);
    }

    private static object? NormalizeValue(object? val) =>
        val is Enum e ? e.ToString() : val;

    private sealed record PendingAudit(
        EntityEntry Entry,
        string EntityName,
        string Action,
        string? OldValues,
        string? NewValues,
        DateTime Timestamp,
        int? UserId,
        string? IpAddress);
}

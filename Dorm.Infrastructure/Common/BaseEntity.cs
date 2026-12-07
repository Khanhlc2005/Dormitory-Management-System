namespace Dorm.Infrastructure.Common;

/// <summary>Moi bang co Id (int identity), CreatedAt, UpdatedAt (UTC).</summary>
public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

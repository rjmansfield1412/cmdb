namespace Cmdb.Domain.Common;

/// <summary>An object defined by its identity rather than its attributes.</summary>
public abstract class Entity<TId>
    where TId : struct
{
    protected Entity(TId id) => Id = id;

    public TId Id { get; private set; }
}

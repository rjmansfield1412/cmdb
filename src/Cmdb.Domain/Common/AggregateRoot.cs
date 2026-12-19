namespace Cmdb.Domain.Common;

/// <summary>
/// The entry point to a consistency boundary. Only aggregate roots are loaded and saved
/// through repositories; other aggregates are referenced by id.
/// </summary>
public abstract class AggregateRoot<TId>(TId id) : Entity<TId>(id)
    where TId : struct;

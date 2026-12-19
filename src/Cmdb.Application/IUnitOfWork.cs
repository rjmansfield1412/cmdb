namespace Cmdb.Application;

/// <summary>Commits all changes made through repositories in the current operation as one transaction.</summary>
public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

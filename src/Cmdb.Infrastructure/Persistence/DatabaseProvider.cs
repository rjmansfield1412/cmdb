namespace Cmdb.Infrastructure.Persistence;

/// <summary>Database technologies the CMDB can run on. Add a value and a branch in <see cref="DependencyInjection"/> to support another.</summary>
public enum DatabaseProvider
{
    Sqlite,
}

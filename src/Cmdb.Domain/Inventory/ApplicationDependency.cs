namespace Cmdb.Domain.Inventory;

/// <summary>Another application in the same zone that this one needs. Part of the <see cref="BusinessApplication"/> aggregate.</summary>
public sealed class ApplicationDependency
{
    internal ApplicationDependency(BusinessApplicationId dependsOnId) => DependsOnId = dependsOnId;

    // For the persistence layer.
    private ApplicationDependency()
    {
    }

    public BusinessApplicationId DependsOnId { get; private set; }
}

namespace Cmdb.Domain.Inventory;

/// <summary>The environment a virtual machine serves. A fixed list.</summary>
public enum DeploymentEnvironment
{
    Production = 1,
    Staging = 2,
    Test = 3,
    Development = 4,
}

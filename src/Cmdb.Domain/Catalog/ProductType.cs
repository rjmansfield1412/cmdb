namespace Cmdb.Domain.Catalog;

/// <summary>Category of a software product in the product catalogue.</summary>
public enum ProductType
{
    Middleware = 1,
    Runtime = 2,
    Database = 3,
    Application = 4,
    Other = 5,

    /// <summary>A Kubernetes distribution or other container platform, for example SUSE Rancher.</summary>
    ContainerPlatform = 6,
}

using Cmdb.Domain.Catalog;
using Cmdb.Domain.Inventory;

namespace Cmdb.Domain.Tests;

internal static class TestData
{
    public static OsReleaseDetails Windows2022(string edition = "Datacenter") =>
        new(OsFamily.Windows, "Microsoft", "Windows Server 2022", edition, "10", "0", new DateOnly(2031, 10, 14));

    public static OsReleaseDetails Rhel9() =>
        new(OsFamily.Linux, "Red Hat", "Red Hat Enterprise Linux", "Server", "9", "4", null);

    public static ProductDetails Iis() => new("Microsoft", "IIS", ProductType.Middleware);

    public static VirtualMachine NewVm(
        string name = "web-01",
        AvailabilityZoneId? zone = null,
        OsCatalogEntryId? os = null,
        DeploymentEnvironment environment = DeploymentEnvironment.Production,
        TeamId? owner = null) =>
        VirtualMachine.Register(
            MachineName.Create(name),
            zone ?? AvailabilityZoneId.New(),
            environment,
            os ?? OsCatalogEntryId.New(),
            "20348.2849",
            owner,
            "Public web server");
}

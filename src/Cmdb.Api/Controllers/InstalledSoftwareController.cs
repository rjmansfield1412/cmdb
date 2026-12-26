using Cmdb.Api.Identity;
using Cmdb.Application.VirtualMachines;
using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

/// <summary>The software installed on one virtual machine. Every response is the VM as it now stands.</summary>
[ApiController]
[Route("api/virtual-machines/{id:guid}/software")]
public sealed class InstalledSoftwareController(VirtualMachineService virtualMachines) : ControllerBase
{
    [HttpPost]
    [RequireRole(Role.Editor)]
    public async Task<ActionResult<VirtualMachineDto>> Install(Guid id, InstallSoftwareInput input, CancellationToken cancellationToken)
    {
        var (softwareId, vm) = await virtualMachines.InstallSoftwareAsync(id, input, cancellationToken).ConfigureAwait(false);
        return Created(new Uri($"/api/virtual-machines/{id}/software/{softwareId}", UriKind.Relative), vm);
    }

    [HttpPut("{softwareId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<VirtualMachineDto> Update(Guid id, Guid softwareId, UpdateSoftwareInput input, CancellationToken cancellationToken) =>
        virtualMachines.UpdateSoftwareAsync(id, softwareId, input, cancellationToken);

    [HttpDelete("{softwareId:guid}")]
    [RequireRole(Role.Editor)]
    public Task<VirtualMachineDto> Uninstall(Guid id, Guid softwareId, CancellationToken cancellationToken) =>
        virtualMachines.UninstallSoftwareAsync(id, softwareId, cancellationToken);
}

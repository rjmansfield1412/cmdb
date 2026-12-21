using Cmdb.Application.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cmdb.Api.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(UserService users) : ControllerBase
{
    /// <summary>Everyone who has signed in, sorted by display name.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    [HttpGet]
    public Task<IReadOnlyList<UserDto>> List(CancellationToken cancellationToken) => users.ListAsync(cancellationToken);
}

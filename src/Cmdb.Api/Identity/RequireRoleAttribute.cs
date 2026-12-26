using Cmdb.Domain.Identity;
using Microsoft.AspNetCore.Authorization;

namespace Cmdb.Api.Identity;

/// <summary>
/// Lets in only people with this role or a higher one. Every endpoint that changes something needs it: without it,
/// anyone signed in could call the endpoint. A test fails when one is missing.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireRoleAttribute(Role role) : AuthorizeAttribute(PolicyFor(role))
{
    public Role Role => role;

    internal static string PolicyFor(Role role) => $"AtLeast{role}";
}

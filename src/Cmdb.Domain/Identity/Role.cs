namespace Cmdb.Domain.Identity;

/// <summary>
/// What a signed-in person may do, from least to most, so roles can be compared. It belongs to a sign-in, not to
/// the stored <see cref="User"/>, because the identity provider decides it each time.
/// </summary>
public enum Role
{
    /// <summary>Sees everything, changes nothing.</summary>
    Reader = 1,

    /// <summary>Changes VMs, their software and applications, and adds products and teams.</summary>
    Editor = 2,

    /// <summary>Also maintains zones and the catalogue, and sees sign-ins in the audit log.</summary>
    Administrator = 3,
}

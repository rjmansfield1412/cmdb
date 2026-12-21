namespace Cmdb.Domain.Common;

/// <summary>
/// Thrown when an operation conflicts with existing data: a name or catalogue key that is already
/// taken, or deleting something that is still in use.
/// </summary>
public class DomainConflictException : DomainException
{
    public DomainConflictException()
    {
    }

    public DomainConflictException(string message)
        : base(message)
    {
    }

    public DomainConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

namespace Cmdb.Application;

/// <summary>Thrown when a request's parameters are out of range (for example a page size of 0). Not a domain rule.</summary>
public sealed class RequestValidationException : Exception
{
    public RequestValidationException()
    {
    }

    public RequestValidationException(string message)
        : base(message)
    {
    }

    public RequestValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

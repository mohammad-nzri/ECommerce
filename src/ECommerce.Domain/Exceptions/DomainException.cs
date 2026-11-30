namespace ECommerce.Domain.Exceptions;

/// <summary>
/// A business rule was violated. Carries a stable machine-readable <see cref="Code"/> for clients.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

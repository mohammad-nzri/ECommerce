namespace ECommerce.Domain.Exceptions;

public class AuthenticationFailedException : DomainException
{
    public AuthenticationFailedException(string code, string message)
        : base(code, message)
    {
    }
}

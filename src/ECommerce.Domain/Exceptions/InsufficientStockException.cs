namespace ECommerce.Domain.Exceptions;

public class InsufficientStockException : ConflictException
{
    public InsufficientStockException(string productId, string productName, int requested, int available)
        : base("insufficient_stock", $"Only {available} unit(s) of '{productName}' are available, {requested} requested.")
    {
        ProductId = productId;
        Requested = requested;
        Available = available;
    }

    public string ProductId { get; }

    public int Requested { get; }

    public int Available { get; }
}

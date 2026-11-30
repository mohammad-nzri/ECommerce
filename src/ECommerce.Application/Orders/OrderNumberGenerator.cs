using System.Security.Cryptography;

namespace ECommerce.Application.Orders;

public static class OrderNumberGenerator
{
    // No 0/O or 1/I so numbers can be read out over the phone.
    private const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string Create(string prefix, DateTime utcNow)
    {
        Span<char> suffix = stackalloc char[6];
        for (var i = 0; i < suffix.Length; i++)
            suffix[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];

        return $"{prefix}-{utcNow:yyyyMMdd}-{suffix}";
    }
}

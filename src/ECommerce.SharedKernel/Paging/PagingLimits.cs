namespace ECommerce.SharedKernel.Paging;

public static class PagingLimits
{
    /// <summary>
    /// Highest page number a list endpoint accepts. Deep offsets are slow in MongoDB and
    /// page * pageSize must stay far away from <see cref="int.MaxValue"/>.
    /// </summary>
    public const int MaxPage = 10_000;
}

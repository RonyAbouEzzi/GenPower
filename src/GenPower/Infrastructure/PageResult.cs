using Microsoft.EntityFrameworkCore;

namespace GenPower.Client.Infrastructure;

public sealed record PageInfo(int RequestedPage, int Total, int PageSize = 20)
{
    public int PageCount => Total == 0 ? 1 : (Total - 1) / PageSize + 1;
    public int Page => Math.Clamp(RequestedPage, 1, PageCount);
    public int Offset => (Page - 1) * PageSize;
    public string QueryKey { get; init; } = "page";
    public string? Anchor { get; init; }
}

public sealed record PageResult<T>(List<T> Items, PageInfo Info)
{
    public static async Task<PageResult<T>> ReadAsync(IOrderedQueryable<T> records, int page, CancellationToken ct, int pageSize = 20)
    {
        var info = new PageInfo(page, await records.CountAsync(ct), pageSize);
        var items = await records.Skip(info.Offset).Take(info.PageSize).ToListAsync(ct);
        return new(items, info);
    }

    public static PageResult<T> Slice(IReadOnlyList<T> records, int page)
    {
        var info = new PageInfo(page, records.Count);
        return new(records.Skip(info.Offset).Take(info.PageSize).ToList(), info);
    }
}

public static class ListSearch
{
    public static string Normalize(string? query)
    {
        var term = query?.Trim() ?? "";
        return term[..Math.Min(term.Length, 120)];
    }

    public static bool Matches(string term, params string?[] values) => term.Length == 0 ||
        values.Any(value => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true);
}

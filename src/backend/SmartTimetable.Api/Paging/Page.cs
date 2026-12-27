namespace SmartTimetable.Api.Paging;

public sealed record Page<T>(IReadOnlyList<T> Items, int Total);

/// <summary>Reads "page" (from 1) and "pageSize" from the address. Values out of range are corrected.</summary>
public sealed record PageRequest(int? Page, int? PageSize)
{
    private const int DefaultSize = 50;
    private const int MaxSize = 100;
    private const int MaxPage = 1_000_000;

    public int Take => Math.Clamp(PageSize ?? DefaultSize, 1, MaxSize);

    public int Skip => (Math.Clamp(Page ?? 1, 1, MaxPage) - 1) * Take;
}

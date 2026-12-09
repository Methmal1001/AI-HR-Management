using HRManagement.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace HRManagement.API.Services;

internal static class QueryExtensions
{
    /// <summary>Counts, then reads one page of an already filtered and ordered query.</summary>
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> query, PagedQuery q, CancellationToken ct)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);
        return new PagedResult<T>(items, q.Page, q.PageSize, total);
    }

    public static bool Desc(this PagedQuery q) => string.Equals(q.SortDir, "desc", StringComparison.OrdinalIgnoreCase);

    public static string? Term(this PagedQuery q) => string.IsNullOrWhiteSpace(q.Search) ? null : q.Search.Trim();
}

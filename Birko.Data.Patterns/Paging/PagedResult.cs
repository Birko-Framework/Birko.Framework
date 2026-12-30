using System.Linq;
using System;
using System.Collections.Generic;

namespace Birko.Data.Patterns.Paging;

/// <summary>
/// Represents a page of results with total count metadata.
/// </summary>
public sealed class PagedResult<T>
{
    /// <summary>
    /// The items in this page.
    /// </summary>
    public IReadOnlyList<T> Items { get; }

    /// <summary>
    /// Total number of items across all pages (before pagination).
    /// </summary>
    public long TotalCount { get; }

    /// <summary>
    /// Current page number (1-based).
    /// </summary>
    public int Page { get; }

    /// <summary>
    /// Number of items per page.
    /// </summary>
    public int PageSize { get; }

    /// <summary>
    /// Total number of pages.
    /// </summary>
    // SH-L276: in long arithmetic and capped at int.MaxValue; the double-to-int cast went negative past int range.
    public int TotalPages => PageSize > 0 ? (int)Math.Min(int.MaxValue, (TotalCount + PageSize - 1) / PageSize) : 0;

    /// <summary>
    /// Whether there is a next page.
    /// </summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>
    /// Whether there is a previous page.
    /// </summary>
    public bool HasPreviousPage => Page > 1;

    public PagedResult(IReadOnlyList<T> items, long totalCount, int page, int pageSize)
    {
        // SH-L275: refused when null, and copied, so the page cannot change behind its read-only face.
        Items = (items ?? throw new ArgumentNullException(nameof(items))).ToArray();
        TotalCount = totalCount;
        Page = page;
        PageSize = pageSize;
    }

    /// <summary>
    /// Creates an empty paged result.
    /// </summary>
    public static PagedResult<T> Empty(int page = 1, int pageSize = 20)
        => new([], 0, Math.Max(1, page), Math.Max(1, pageSize)); // SH-L277: clamped as the paging wrappers clamp
}

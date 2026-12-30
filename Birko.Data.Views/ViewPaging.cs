using System;

namespace Birko.Data.Views;

/// <summary>
/// TASK-180 (SH-L356, SH-L358): one answer for a view query's paging arguments. A negative offset went to Elasticsearch,
/// which refused the search, while MongoDB dropped it; a limit of 0 was no rows on Elasticsearch and every row on MongoDB.
/// A negative value is now refused by name everywhere, and a limit of 0 is no rows.
/// </summary>
public static class ViewPaging
{
    public static void Require(int? limit, int? offset)
    {
        if (limit < 0) throw new ArgumentOutOfRangeException(nameof(limit), limit, "A limit is 0 or more.");
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset), offset, "An offset is 0 or more.");
    }
}

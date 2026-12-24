using Caliber.Domain.Common;

namespace Caliber.Api.Common;

/// <summary>
/// The part of a list, from the address of the request. A parameter of this type must not be
/// called "page": ASP.NET Core would then look for "page.page" and silently use the first page.
/// </summary>
/// <param name="Page">1 for the first page.</param>
/// <param name="Size">Items per page, up to 100.</param>
public sealed record PageQuery(int Page = 1, int Size = 20)
{
    internal Page ToPage() => new(Page, Size);
}

/// <summary>One page of a list.</summary>
/// <typeparam name="T">What the list holds.</typeparam>
/// <param name="Items">The items of this page.</param>
/// <param name="Total">Number of items on all pages together.</param>
public sealed record PageResponse<T>(IReadOnlyList<T> Items, int Total)
{
    internal static PageResponse<T> From<TSource>(PagedList<TSource> list, Func<TSource, T> convert) =>
        new([.. list.Items.Select(convert)], list.Total);
}

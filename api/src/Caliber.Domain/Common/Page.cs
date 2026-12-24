namespace Caliber.Domain.Common;

/// <summary>Which part of a long list is wanted.</summary>
public sealed record Page
{
    /// <summary>Longest page, so one request cannot read a whole table.</summary>
    public const int MaxSize = 100;

    /// <summary>Creates a page.</summary>
    /// <param name="number">1 for the first page.</param>
    /// <param name="size">Items per page, from 1 to 100.</param>
    public Page(int number, int size)
    {
        Number = Guard.Range(number, 1, 100_000, "page.number", "The page");
        Size = Guard.Range(size, 1, MaxSize, "page.size", "The page size");
    }

    /// <summary>1 for the first page.</summary>
    public int Number { get; }

    /// <summary>Items per page.</summary>
    public int Size { get; }

    /// <summary>How many items come before this page.</summary>
    public int Skip => (Number - 1) * Size;
}

/// <summary>One page of a list, and how long the whole list is.</summary>
/// <typeparam name="T">What the list holds.</typeparam>
/// <param name="Items">The items of this page.</param>
/// <param name="Total">Number of items on all pages together.</param>
public sealed record PagedList<T>(IReadOnlyList<T> Items, int Total);

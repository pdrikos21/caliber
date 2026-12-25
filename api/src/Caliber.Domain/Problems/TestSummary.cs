namespace Caliber.Domain.Problems;

/// <summary>A test without its content, so it is safe to show even for a hidden one.</summary>
/// <param name="Id">The test.</param>
/// <param name="Position">Place in the list, starting at 1.</param>
/// <param name="IsHidden">Whether candidates may never see its content.</param>
public sealed record TestSummary(Guid Id, int Position, bool IsHidden);

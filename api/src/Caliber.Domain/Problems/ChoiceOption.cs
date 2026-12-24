using Caliber.Domain.Common;

namespace Caliber.Domain.Problems;

/// <summary>One of the four answers of a multiple choice question.</summary>
public sealed class ChoiceOption
{
    /// <summary>Creates an option.</summary>
    /// <param name="text">The answer, up to 1000 characters.</param>
    /// <param name="isCorrect">Whether it is the right one.</param>
    public ChoiceOption(string text, bool isCorrect)
    {
        Id = Guid.CreateVersion7();
        Text = Guard.Text(text, 1000, "option.text", "The text of an option");
        IsCorrect = isCorrect;
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private ChoiceOption() => Text = null!;

    /// <summary>Identity of the option. Candidates answer with it, so the shuffled order does not matter.</summary>
    public Guid Id { get; private set; }

    /// <summary>Place in the author's order, starting at 1. Candidates see a shuffled order.</summary>
    public int Position { get; internal set; }

    /// <summary>The answer as candidates read it.</summary>
    public string Text { get; private set; }

    /// <summary>True for the right answer. It must never reach a candidate's browser.</summary>
    public bool IsCorrect { get; private set; }
}

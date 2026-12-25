using Caliber.Domain.Attempts;
using Caliber.Domain.Common;
using Caliber.Domain.Problems;

namespace Caliber.Domain.Submissions;

/// <summary>
/// The option that a candidate chose. There is one per question, and the last choice counts. The
/// class does not say whether it is right: the points are counted after the attempt.
/// </summary>
public sealed class ChoiceAnswer
{
    /// <summary>Only an attempt creates answers, because it knows whether the time still runs.</summary>
    internal ChoiceAnswer(Attempt attempt, Guid questionId, ProblemVersion version, Guid optionId, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        AttemptId = attempt.Id;
        QuestionId = questionId;
        Change(version, optionId, now);
    }

    /// <summary>For EF Core only, which fills every property right after.</summary>
    private ChoiceAnswer()
    {
    }

    /// <summary>Identity of the answer.</summary>
    public Guid Id { get; private set; }

    /// <summary>The attempt it belongs to.</summary>
    public Guid AttemptId { get; private set; }

    /// <summary>The question inside the assessment.</summary>
    public Guid QuestionId { get; private set; }

    /// <summary>The chosen option.</summary>
    public Guid OptionId { get; private set; }

    /// <summary>When the candidate chose it.</summary>
    public DateTimeOffset AnsweredAt { get; private set; }

    /// <summary>Replaces the choice.</summary>
    internal void Change(ProblemVersion version, Guid optionId, DateTimeOffset now)
    {
        Guard.Against(version.Kind != ProblemKind.MultipleChoice, "answer.kind", "This question needs code and not an option.");
        Guard.Against(version.Options.All(option => option.Id != optionId), "answer.option",
            "This option does not belong to the question.");
        OptionId = optionId;
        AnsweredAt = now;
    }
}

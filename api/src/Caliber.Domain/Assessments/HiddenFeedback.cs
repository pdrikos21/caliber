namespace Caliber.Domain.Assessments;

/// <summary>What a candidate hears about the hidden tests of a program or a query.</summary>
public enum HiddenFeedback
{
    /// <summary>
    /// The verdict of each one. The most helpful choice, but whoever submits often enough can learn
    /// something about their content from it. It is 0 because older assessments work like this.
    /// </summary>
    EachTest = 0,

    /// <summary>How many of them passed, and nothing else. This is what a new assessment starts with.</summary>
    OnlyTheNumber = 1,

    /// <summary>Nothing while the time runs, and how many of them passed when it is over.</summary>
    AfterTheEnd = 2,
}

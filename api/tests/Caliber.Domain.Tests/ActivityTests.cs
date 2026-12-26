using Caliber.Domain.Accounts;
using Caliber.Domain.Activity;
using Caliber.Domain.Assessments;
using Caliber.Domain.Attempts;

namespace Caliber.Domain.Tests;

/// <summary>What may be recorded, and what becomes of it when parts arrive late, twice or never.</summary>
public class ActivityTests
{
    private static readonly Guid Question = Guid.NewGuid();
    private static readonly Guid Python = Guid.NewGuid();
    private static readonly Guid Tab = Guid.NewGuid();

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Only_what_the_candidate_was_told_is_kept(bool events, bool writing)
    {
        Attempt attempt = Started(events, writing);
        ActivityChunk moments = new(Tab, 0, [new Moment(MomentKind.Left, 5)], []);
        ActivityChunk pieces = new(Tab, 0, [], [Piece(0, "")]);
        Assert.Equal(events, IsKept(attempt, moments));
        Assert.Equal(writing, IsKept(attempt, pieces));
    }

    [Fact]
    public void Somebody_who_read_less_cannot_start()
    {
        Notice everything = new(true, true, true);
        Assert.True(everything.Covers(new Notice(Events: true)));
        Assert.False(new Notice(Similarity: true, Writing: true).Covers(everything));
        Assert.True(default(Notice).Covers(default));
    }

    [Fact]
    public void The_last_seconds_may_arrive_after_the_end()
    {
        Attempt attempt = Started(events: true, writing: false);
        ActivityChunk chunk = new(Tab, 0, [new Moment(MomentKind.Left, 5)], []);
        attempt.Finish(Some.Now.AddMinutes(10));
        attempt.EnsureRecordable(chunk, Some.Now.AddMinutes(10).AddSeconds(59));
        Assert.Equal("attempt.over", Some.BrokenRule(() => attempt.EnsureRecordable(chunk, Some.Now.AddMinutes(11))));
    }

    [Fact]
    public void Nonsense_is_refused()
    {
        Moment[] none = [];
        Edit fine = new(1, 0, 0, "a");
        Assert.All(
            new Action[]
            {
                () => _ = new ActivityChunk(Tab, -1, none, []),
                () => _ = new ActivityChunk(Tab, 0, [new Moment(MomentKind.Left, -1)], []),
                () => _ = new ActivityChunk(Tab, 0, [new Moment(MomentKind.Pasted, 1)], []),
                () => _ = new ActivityChunk(Tab, 0, [new Moment(MomentKind.Left, 1, new PastedText(Question, 1, 1, false))], []),
                () => _ = new ActivityChunk(Tab, 0, none, [Piece(0, "", fine with { From = -1 })]),
                () => _ = new ActivityChunk(Tab, 0, none, [Piece(0, "", fine with { At = long.MaxValue })]),
                () => _ = new ActivityChunk(Tab, 0, none, [Piece(0, new string('a', ActivityChunk.MaxTextLength + 1))]),
                () => _ = new ActivityChunk(Tab, 0, none, [Piece(0, "", [.. Enumerable.Repeat(fine, ActivityChunk.MaxEntries + 1)])]),
            },
            create => Assert.Equal("activity.invalid", Some.BrokenRule(create)));

        // Empty changes count as well, so nobody gets a million of them for nothing.
        Assert.True(new ActivityChunk(Tab, 0, none, [Piece(0, "", fine with { Text = "" })]).Size > 80);
    }

    [Fact]
    public void An_absence_ends_when_any_page_is_in_front_again()
    {
        Recording recording = new(
        [
            // Two tabs of the same attempt. Going from one to the other is no absence.
            Moments(Tab, 0, (MomentKind.Back, 0), (MomentKind.Left, 10_000)),
            Moments(Guid.NewGuid(), 0, (MomentKind.Back, 10_005), (MomentKind.Left, 20_000), (MomentKind.Left, 21_000)),
            // The page was reloaded meanwhile, so another session ends the absence.
            Moments(Guid.NewGuid(), 0, (MomentKind.Back, 65_000), (MomentKind.Left, 90_000)),
        ]);
        Assert.Equal<AwayTime>([new(20_000, 65_000), new(90_000, 100_000)], recording.AwayTimes(100_000));
        Assert.Empty(new Recording([]).AwayTimes(100_000));
    }

    [Fact]
    public void A_piece_grows_over_several_chunks()
    {
        Edit a = new(10, 0, 0, "a");
        Edit b = new(20, 1, 0, "b", PasteOrigin.Elsewhere);
        Recording recording = new(
        [
            // They arrived in the wrong order.
            new ActivityChunk(Tab, 1, [], [Piece(0, null, b), Piece(1, "second")]),
            new ActivityChunk(Tab, 0, [], [Piece(0, "start", a)]),
        ]);
        IReadOnlyList<WrittenPiece> pieces = recording.WritingOf(Question);
        Assert.Equal(["start", "second"], pieces.Select(piece => piece.Start.Text));
        Assert.Equal<Edit>([a, b], pieces[0].Edits);
        Assert.All(pieces, piece => Assert.False(piece.IsBroken));
        Assert.Empty(recording.WritingOf(Guid.NewGuid()));
    }

    [Fact]
    public void After_a_missing_chunk_a_piece_ends_and_the_next_one_is_whole()
    {
        Edit edit = new(10, 0, 0, "a");
        Recording recording = new(
        [
            new ActivityChunk(Tab, 0, [], [Piece(0, "first", edit)]),
            // Number 1 never arrived. The places in the text of number 2 would be wrong.
            new ActivityChunk(Tab, 2, [], [Piece(0, null, edit), Piece(1, "second", edit)]),
            new ActivityChunk(Tab, 3, [], [Piece(0, null, edit), Piece(1, null, edit)]),
        ]);
        Assert.Equal(
            ["first: 1, True", "second: 2, False"],
            recording.WritingOf(Question).Select(piece => $"{piece.Start.Text}: {piece.Edits.Count}, {piece.IsBroken}"));
    }

    private static WritingPiece Piece(int number, string? start, params Edit[] edits) =>
        new(number, Question, Python, start is null ? null : new PieceStart(number, start), edits);

    private static ActivityChunk Moments(Guid session, int number, params (MomentKind Kind, long At)[] moments) =>
        new(session, number, [.. moments.Select(moment => new Moment(moment.Kind, moment.At))], []);

    private static bool IsKept(Attempt attempt, ActivityChunk chunk)
    {
        try
        {
            attempt.EnsureRecordable(chunk, Some.Now.AddMinutes(1));
            return true;
        }
        catch (Common.DomainException exception) when (exception.Code == "activity.not_told")
        {
            return false;
        }
    }

    private static Attempt Started(bool events, bool writing)
    {
        Problems.Problem problem = new(null, "Sum", Problems.Difficulty.Easy, Some.Choice());
        Assessment assessment = new(Guid.NewGuid(), "Backend", 60);
        assessment.AddQuestion(problem, 10);
        assessment.Publish([problem.Current], new HashSet<Guid>(), Some.Now);
        assessment.Record(events, writing);
        Email email = new("maria@example.com");
        Attempt attempt = CandidateInvitation.Create(assessment, email, [], Guid.NewGuid(), 7, Some.Now)
            .Invitation.Accept(Guid.NewGuid(), email, Some.Now);
        attempt.Start(assessment, Some.Now, assessment.Notice);
        return attempt;
    }
}

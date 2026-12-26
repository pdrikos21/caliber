using Caliber.Domain.Activity;
using MongoDB.Bson.Serialization.Attributes;

namespace Caliber.Infrastructure.Activity;

/// <summary>
/// One chunk in MongoDB. The names are short, because a busy hour has thousands of changes. Its id
/// starts with the attempt, so everything of an attempt is found with the index of the ids.
/// </summary>
[BsonIgnoreExtraElements]
internal sealed class ActivityDocument
{
    [BsonId]
    public required string Id { get; init; }

    [BsonElement("receivedAt")]
    public required DateTime ReceivedAt { get; init; }

    [BsonElement("size")]
    public required long Size { get; init; }

    [BsonElement("session")]
    public required string Session { get; init; }

    [BsonElement("number")]
    public required int Number { get; init; }

    [BsonElement("moments")]
    public required IReadOnlyList<MomentEntry> Moments { get; init; }

    [BsonElement("pieces")]
    public required IReadOnlyList<PieceEntry> Pieces { get; init; }

    public static ActivityDocument From(string id, ActivityChunk chunk, DateTimeOffset receivedAt) => new()
    {
        Id = id,
        ReceivedAt = receivedAt.UtcDateTime,
        Size = chunk.Size,
        Session = chunk.Session.ToString(),
        Number = chunk.Number,
        Moments = [.. chunk.Moments.Select(MomentEntry.From)],
        Pieces = [.. chunk.Pieces.Select(PieceEntry.From)],
    };

    /// <summary>The chunk without anything that is about MongoDB.</summary>
    public ActivityChunk ToChunk() => new(
        Guid.Parse(Session), Number, [.. Moments.Select(moment => moment.ToMoment())], [.. Pieces.Select(piece => piece.ToPiece())]);

    /// <summary>Something that happened. The last four are only there for a paste.</summary>
    [BsonIgnoreExtraElements]
    internal sealed class MomentEntry
    {
        [BsonElement("kind")]
        public required int Kind { get; init; }

        [BsonElement("at")]
        public required long At { get; init; }

        [BsonElement("question"), BsonIgnoreIfNull]
        public string? QuestionId { get; init; }

        [BsonElement("length"), BsonIgnoreIfNull]
        public int? Length { get; init; }

        [BsonElement("lines"), BsonIgnoreIfNull]
        public int? Lines { get; init; }

        [BsonElement("own"), BsonIgnoreIfNull]
        public bool? IsOwn { get; init; }

        public static MomentEntry From(Moment moment) => new()
        {
            Kind = (int)moment.Kind,
            At = moment.At,
            QuestionId = moment.Pasted?.QuestionId.ToString(),
            Length = moment.Pasted?.Length,
            Lines = moment.Pasted?.Lines,
            IsOwn = moment.Pasted?.IsOwn,
        };

        public Moment ToMoment() => new(
            (MomentKind)Kind,
            At,
            QuestionId is null ? null : new PastedText(Guid.Parse(QuestionId), Length ?? 0, Lines ?? 0, IsOwn ?? false));
    }

    /// <summary>A piece of writing.</summary>
    [BsonIgnoreExtraElements]
    internal sealed class PieceEntry
    {
        [BsonElement("number")]
        public required int Number { get; init; }

        [BsonElement("question")]
        public required string QuestionId { get; init; }

        [BsonElement("language")]
        public required string LanguageId { get; init; }

        [BsonElement("startAt"), BsonIgnoreIfNull]
        public long? StartAt { get; init; }

        [BsonElement("start"), BsonIgnoreIfNull]
        public string? Start { get; init; }

        [BsonElement("edits")]
        public required IReadOnlyList<EditEntry> Edits { get; init; }

        public static PieceEntry From(WritingPiece piece) => new()
        {
            Number = piece.Number,
            QuestionId = piece.QuestionId.ToString(),
            LanguageId = piece.LanguageId.ToString(),
            StartAt = piece.Start?.At,
            Start = piece.Start?.Text,
            Edits = [.. piece.Edits.Select(EditEntry.Entry)],
        };

        public WritingPiece ToPiece() => new(
            Number,
            Guid.Parse(QuestionId),
            Guid.Parse(LanguageId),
            StartAt is { } at ? new PieceStart(at, Start ?? string.Empty) : null,
            [.. Edits.Select(edit => edit.ToEdit())]);
    }

    /// <summary>A change.</summary>
    [BsonIgnoreExtraElements]
    internal sealed class EditEntry
    {
        [BsonElement("a")]
        public required long At { get; init; }

        [BsonElement("f")]
        public required int From { get; init; }

        [BsonElement("r"), BsonIgnoreIfDefault]
        public int Removed { get; init; }

        [BsonElement("t"), BsonIgnoreIfNull]
        public string? Text { get; init; }

        [BsonElement("p"), BsonIgnoreIfNull]
        public int? Paste { get; init; }

        // Named Entry, because "From" is already the place in the text.
        public static EditEntry Entry(Edit edit) => new()
        {
            At = edit.At,
            From = edit.From,
            Removed = edit.Removed,
            Text = edit.Text.Length == 0 ? null : edit.Text,
            Paste = (int?)edit.Paste,
        };

        public Edit ToEdit() => new(At, From, Removed, Text ?? string.Empty, (PasteOrigin?)Paste);
    }
}

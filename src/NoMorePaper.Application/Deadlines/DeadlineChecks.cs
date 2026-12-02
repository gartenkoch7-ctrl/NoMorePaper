using NoMorePaper.Application.Recognition;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Application.Deadlines;

/// <summary>
/// Checks the deadlines the local LLM read against the text (ADR-0028, F6) and makes them
/// <see cref="Deadline"/>s, like <see cref="RecognitionChecks"/> does for the fields. The model's answer is
/// untrusted data: it can be wrong, or steered by the text. A deadline whose kind or day fails is dropped; an
/// amount or a time that fails only loses that value.
/// </summary>
public static class DeadlineChecks
{
    /// <summary>Most deadlines taken from one document.</summary>
    public const int MaxDeadlines = 5;

    /// <summary>Deadlines due longer ago than this are not created (an old letter's deadlines are over).</summary>
    public const int MaxDaysPast = 60;

    /// <summary>Name of a dropped value in the rejected list; fixed words, safe to log.</summary>
    public const string Kind = "kind";

    public const string Date = "date";

    public const string Past = "past";

    public const string Time = "time";

    public const string Amount = "amount";

    /// <param name="candidates">The deadlines as the model read them.</param>
    /// <param name="text">The full OCR text of the document.</param>
    /// <param name="documentId">The document they belong to.</param>
    /// <param name="documentDate">The document date, or the day it arrived when it has none; spans count from it.</param>
    /// <param name="today">Today's date in UTC.</param>
    /// <param name="at">When they are recognized.</param>
    /// <returns>
    /// The deadlines to keep, at most <see cref="MaxDeadlines"/>, one per kind and day (a repeated one adds only
    /// what the first lacks); and the names of the dropped values (<see cref="Date"/>, …), once per value.
    /// </returns>
    public static (IReadOnlyList<Deadline> Deadlines, IReadOnlyList<string> Rejected) Apply(
        IReadOnlyList<DeadlineCandidate> candidates, string text, Guid documentId, DateOnly documentDate, DateOnly today, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(text);
        var rejected = new List<string>();
        var kept = new List<DeadlineCandidate>();
        foreach (var candidate in candidates)
        {
            if (Check(candidate, text, documentDate, today, rejected) is not { } checkedCandidate)
            {
                continue;
            }

            var same = kept.FindIndex(other => other.Kind == checkedCandidate.Kind && other.Date == checkedCandidate.Date);
            if (same >= 0)
            {
                kept[same] = Merge(kept[same], checkedCandidate);
            }
            else if (kept.Count < MaxDeadlines)
            {
                kept.Add(checkedCandidate);
            }
        }

        var deadlines = kept
            .Select(candidate => Deadline.Recognize(
                documentId, candidate.Kind!.Value, candidate.Date!.Value, candidate.Time, candidate.What, candidate.Amount, at))
            .ToList();
        return (deadlines, rejected);
    }

    // The candidate with its due date resolved into Date (Day, Month and Relative cleared) and every value the
    // text does not back dropped; null when kind or day fail.
    private static DeadlineCandidate? Check(
        DeadlineCandidate candidate, string text, DateOnly documentDate, DateOnly today, List<string> rejected)
    {
        if (candidate.Kind is not { } kind || !Enum.IsDefined(kind))
        {
            rejected.Add(Kind);
            return null;
        }

        if (DueDate(candidate, text, documentDate) is not { } due || due < documentDate)
        {
            rejected.Add(Date);
            return null;
        }

        if (due < today.AddDays(-MaxDaysPast))
        {
            rejected.Add(Past);
            return null;
        }

        var time = candidate.Time;
        if (time is not null && kind != DeadlineKind.Appointment)
        {
            rejected.Add(Time);
            time = null;
        }

        var amount = candidate.Amount;
        if (amount is not null && !AmountNotation.AppearsIn(amount.Value, text))
        {
            rejected.Add(Amount);
            amount = null;
        }

        return new DeadlineCandidate(kind, due, Day: null, Month: null, Relative: null, time, Cut(candidate.What), amount);
    }

    // A day must be written in the text (day and month; its year too, else the next such day counts, F6); a
    // span must be written too, else the model made it up.
    private static DateOnly? DueDate(DeadlineCandidate candidate, string text, DateOnly documentDate)
    {
        if (candidate.Date is { } date)
        {
            if (!DayMonthNotation.AppearsIn(date.Day, date.Month, text))
            {
                return null;
            }

            return DateNotation.YearAppearsIn(date.Year, text)
                ? date
                : DeadlineDate.Resolve(null, null, date.Day, date.Month, documentDate);
        }

        if (candidate is { Day: { } day, Month: { } month })
        {
            return DayMonthNotation.AppearsIn(day, month, text) ? DeadlineDate.Resolve(null, null, day, month, documentDate) : null;
        }

        if (candidate.Relative is { } span)
        {
            return DeadlineHints.Spans(text).Contains(span) ? DeadlineDate.Resolve(null, span, null, null, documentDate) : null;
        }

        return null;
    }

    private static DeadlineCandidate Merge(DeadlineCandidate first, DeadlineCandidate repeated) => first with
    {
        Time = first.Time ?? repeated.Time,
        What = first.What ?? repeated.What,
        Amount = first.Amount ?? repeated.Amount,
    };

    private static string? Cut(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length <= Deadline.MaxWhatLength)
        {
            return trimmed;
        }

        // Never between the two halves of a character outside the BMP (emoji).
        var end = char.IsHighSurrogate(trimmed[Deadline.MaxWhatLength - 1]) ? Deadline.MaxWhatLength - 1 : Deadline.MaxWhatLength;
        return trimmed[..end].TrimEnd();
    }
}

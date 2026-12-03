using System.Globalization;
using System.Text.Json;
using NoMorePaper.Application.Deadlines;
using NoMorePaper.Domain.Deadlines;
using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Infrastructure.Recognition;

/// <summary>
/// Reads the model's answer to the deadline request (<see cref="DeadlineSchema"/>) into candidates. The grammar
/// fixes the form, not the values: a value of the wrong type or out of range becomes empty, and
/// <see cref="DeadlineChecks"/> decides what is kept. A date with year 0000 is a day without year (F6). Pure logic.
/// </summary>
public static class DeadlineAnswer
{
    /// <exception cref="InvalidDataException">The answer is no JSON object with a list of deadlines.</exception>
    public static DeadlineAssessment Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            using var json = JsonDocument.Parse(content);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("deadlines", out var deadlines) || deadlines.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("The answer lacks the deadlines.");
            }

            return new DeadlineAssessment([.. deadlines.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.Object)
                .Take(DeadlineChecks.MaxDeadlines)
                .Select(Candidate)]);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The answer is no JSON.", exception);
        }
    }

    private static DeadlineCandidate Candidate(JsonElement item)
    {
        var (date, day, month) = Day(Text(item, "date"));
        return new DeadlineCandidate(
            Kind(Text(item, "kind")),
            date,
            day,
            month,
            Relative(item),
            Time(Text(item, "time")),
            Text(item, "what"),
            Amount(item));
    }

    private static DeadlineKind? Kind(string? name) =>
        Enum.GetValues<DeadlineKind>().Select(kind => (DeadlineKind?)kind)
            .FirstOrDefault(kind => string.Equals(DeadlineTitle.KindName(kind!.Value), name, StringComparison.OrdinalIgnoreCase));

    // "2026-12-15" is a date; "0000-12-15" a day and month without year.
    private static (DateOnly? Date, int? Day, int? Month) Day(string? text)
    {
        if (text is not { Length: 10 } || text[4] != '-' || text[7] != '-'
            || !int.TryParse(text.AsSpan(0, 4), NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(text.AsSpan(5, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var month)
            || !int.TryParse(text.AsSpan(8, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var day))
        {
            return (null, null, null);
        }

        if (year == 0)
        {
            return month is >= 1 and <= 12 && day is >= 1 and <= 31 ? (null, day, month) : (null, null, null);
        }

        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? (date, null, null)
            : (null, null, null);
    }

    private static RelativeSpan? Relative(JsonElement item)
    {
        if (!item.TryGetProperty("relative", out var relative) || relative.ValueKind != JsonValueKind.Object
            || !relative.TryGetProperty("amount", out var amount) || amount.ValueKind != JsonValueKind.Number
            || !amount.TryGetInt32(out var count))
        {
            return null;
        }

        var unit = DeadlineSchema.UnitNames.ToList().FindIndex(name => string.Equals(name, Text(relative, "unit"), StringComparison.OrdinalIgnoreCase));
        if (unit < 0 || count < 1)
        {
            return null;
        }

        try
        {
            return new RelativeSpan(count, (RelativeUnit)unit);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static TimeOnly? Time(string? text) =>
        TimeOnly.TryParseExact(text, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    private static Money? Amount(JsonElement item)
    {
        if (!item.TryGetProperty("amount", out var amount) || amount.ValueKind != JsonValueKind.Number || !amount.TryGetDecimal(out var value))
        {
            return null;
        }

        value = decimal.Round(value, Money.MaxDecimalPlaces);
        if (value <= 0 || value > Money.MaxAbsoluteValue)
        {
            return null;
        }

        var currency = Text(item, "currency");
        return new Money(value, currency is { Length: 3 } && currency.All(char.IsAsciiLetterUpper) ? currency : OllamaAnswer.DefaultCurrency);
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } text
            && !string.IsNullOrWhiteSpace(text)
            ? text.Trim()
            : null;
}

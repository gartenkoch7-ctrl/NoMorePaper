using NoMorePaper.Contracts.Classification;
using NoMorePaper.Contracts.Deadlines;

namespace NoMorePaper.Web.Client.Tests.Deadlines;

/// <summary>Made-up deadlines for the tests of the deadlines page logic.</summary>
internal static class DeadlineSamples
{
    /// <summary>A Monday.</summary>
    public static readonly DateOnly Today = new(2026, 12, 14);

    public static DeadlineDto Deadline(
        DateOnly due,
        DeadlineKindDto kind = DeadlineKindDto.Payment,
        DeadlineStateDto state = DeadlineStateDto.Open,
        bool automatic = false,
        bool past = false,
        TimeOnly? time = null,
        string? what = null,
        MoneyDto? amount = null,
        string? correspondent = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Rechnung", kind, due, time, what, amount, state, automatic, past,
            CanEdit: true, InCalendar: false, correspondent);
}

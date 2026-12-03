using NoMorePaper.Contracts.Deadlines;

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// Compares a deadline entered by hand with the ones already recognized for the document. The server confirms an
/// identical recognized deadline instead of adding a second one (same kind, day, time and description); one that
/// differs only in time or description may be another matter on that day, so the person is asked first. Pure logic.
/// </summary>
public static class DeadlineDuplicates
{
    /// <summary>The recognized open deadline the entry would be confirmed as; <c>null</c> when there is none.</summary>
    public static DeadlineDto? Identical(IEnumerable<DeadlineDto> items, DeadlineFormValues entered) =>
        Recognized(items, entered).FirstOrDefault(item => item.DueTime == entered.DueTime && SaysTheSame(item.What, entered.What));

    /// <summary>A recognized open deadline of the same kind and day that is not the same thing; <c>null</c> when there is none.</summary>
    public static DeadlineDto? Similar(IEnumerable<DeadlineDto> items, DeadlineFormValues entered) =>
        Recognized(items, entered).FirstOrDefault(item => item.DueTime != entered.DueTime || !SaysTheSame(item.What, entered.What));

    private static IEnumerable<DeadlineDto> Recognized(IEnumerable<DeadlineDto> items, DeadlineFormValues entered) =>
        items.Where(item => item.Automatic && item.State == DeadlineStateDto.Open && item.Kind == entered.Kind && item.DueDate == entered.DueDate);

    // Both without a description, or the same one (case aside), as the server decides it.
    private static bool SaysTheSame(string? recognized, string? entered)
    {
        var left = string.IsNullOrWhiteSpace(recognized) ? null : recognized.Trim();
        var right = string.IsNullOrWhiteSpace(entered) ? null : entered.Trim();
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
    }
}

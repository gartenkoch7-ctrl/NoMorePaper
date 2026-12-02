using NoMorePaper.Domain.Documents;

namespace NoMorePaper.Domain.Deadlines;

/// <summary>
/// The rule whether a deadline belongs in an account's calendar and Home Assistant reminders (ADR-0012,
/// ADR-0028). Calendar sync and the integration API both use it, so they never disagree. A deadline belongs
/// there while it is open and not past, the account sees its document (not in the trash; a private one only
/// its owner), and the account's setting for the kind adopts it: automatically, or after confirmation once it
/// was confirmed, changed or added by hand; never with <see cref="DeadlineAdoption.Never"/>.
/// </summary>
public static class DeadlineEligibility
{
    /// <summary>Applies the rule with the document itself.</summary>
    /// <param name="accountId">The account whose calendar or reminders are meant.</param>
    /// <param name="setting">The account's setting for the deadline's kind (<see cref="DeadlineDefaults.Complete"/>).</param>
    /// <param name="today">The current day in the household's time zone.</param>
    /// <returns>The day to remind on (<see cref="RemindOn"/>), or <c>null</c> when it does not belong there.</returns>
    /// <exception cref="ArgumentException">The deadline is not the document's, or the setting is for another kind.</exception>
    public static DateOnly? For(Deadline deadline, Document document, Guid accountId, DeadlineKindSetting setting, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        ArgumentNullException.ThrowIfNull(document);
        if (deadline.DocumentId != document.Id)
        {
            throw new ArgumentException("The deadline belongs to another document.", nameof(document));
        }

        return For(deadline, document.IsVisibleTo(accountId), setting, today);
    }

    /// <summary>
    /// Applies the rule when the caller already knows whether the account sees the document, e.g. from a
    /// query that filters by visibility and trash like the lists do.
    /// </summary>
    /// <param name="documentVisible">Whether the account sees the document (<see cref="Document.IsVisibleTo"/>).</param>
    /// <returns>The day to remind on (<see cref="RemindOn"/>), or <c>null</c> when it does not belong there.</returns>
    /// <exception cref="ArgumentException">The setting is for another kind.</exception>
    public static DateOnly? For(Deadline deadline, bool documentVisible, DeadlineKindSetting setting, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        ArgumentNullException.ThrowIfNull(setting);
        if (setting.Kind != deadline.Kind)
        {
            throw new ArgumentException("The setting is for another kind.", nameof(setting));
        }

        var adopted = setting.Adoption switch
        {
            DeadlineAdoption.Automatic => true,
            DeadlineAdoption.AfterConfirmation => !deadline.IsAutomatic,
            _ => false,
        };
        var belongs = adopted && documentVisible && deadline.State == DeadlineState.Open && !deadline.IsPast(today);
        return belongs ? RemindOn(deadline, setting) : null;
    }

    /// <summary>The day to remind on: the due date minus the lead time of the kind.</summary>
    /// <exception cref="ArgumentException">The setting is for another kind.</exception>
    public static DateOnly RemindOn(Deadline deadline, DeadlineKindSetting setting)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        ArgumentNullException.ThrowIfNull(setting);
        if (setting.Kind != deadline.Kind)
        {
            throw new ArgumentException("The setting is for another kind.", nameof(setting));
        }

        return deadline.DueDate.AddDays(-setting.LeadDays);
    }
}

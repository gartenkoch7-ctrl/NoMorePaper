using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Infrastructure.Deadlines;

/// <summary>
/// A row of <c>deadline_kind_settings</c>: an account's own setting of one kind. A kind without a row has its
/// factory setting (<see cref="DeadlineDefaults"/>).
/// </summary>
internal sealed class DeadlineKindSettingRow
{
    public Guid AccountId { get; set; }

    public DeadlineKind Kind { get; set; }

    public DeadlineAdoption Adoption { get; set; }

    /// <summary>0 to <see cref="DeadlineKindSetting.MaxLeadDays"/>.</summary>
    public int LeadDays { get; set; }
}

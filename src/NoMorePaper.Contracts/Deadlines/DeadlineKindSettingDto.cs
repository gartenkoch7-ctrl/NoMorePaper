namespace NoMorePaper.Contracts.Deadlines;

/// <summary>
/// The signed-in account's setting for one kind (<c>GET/PUT /api/account/deadline-kinds</c>); the list has one
/// entry per kind.
/// </summary>
/// <param name="LeadDays">Days the reminder comes before the due date, 0 to 90.</param>
public sealed record DeadlineKindSettingDto(DeadlineKindDto Kind, DeadlineAdoptionDto Adoption, int LeadDays);

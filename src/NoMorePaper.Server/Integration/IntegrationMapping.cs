using NoMorePaper.Application.Integration;
using NoMorePaper.Contracts.Accounts;
using NoMorePaper.Contracts.Integration.V1;
using NoMorePaper.Domain.Deadlines;

namespace NoMorePaper.Server.Integration;

/// <summary>From the integration use cases to the DTOs of the token management and of <c>/api/v1</c>. Pure logic.</summary>
internal static class IntegrationMapping
{
    public static ApiTokenDto ToDto(this ApiToken token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return new ApiTokenDto(token.Id, token.Name, token.IncludePrivate, token.CreatedAt, token.LastUsedAt, (ApiTokenScopeDto)token.Scope);
    }

    public static SummaryV1Dto ToV1(this IntegrationCounts counts)
    {
        ArgumentNullException.ThrowIfNull(counts);
        return new SummaryV1Dto(counts.ToReview, counts.NewDocuments, counts.OpenDeadlines, counts.OverdueDeadlines);
    }

    public static DeadlineV1Dto ToV1(this IntegrationDeadline deadline)
    {
        ArgumentNullException.ThrowIfNull(deadline);
        return new DeadlineV1Dto(
            deadline.Id,
            deadline.Kind.ToV1(),
            deadline.DueDate,
            deadline.DueTime,
            deadline.Title,
            deadline.Link,
            deadline.RemindOn,
            deadline.Confirmed,
            deadline.Overdue);
    }

    // Spelled out, so renaming a kind of the app cannot change v1 (F12).
    private static DeadlineKindV1Dto ToV1(this DeadlineKind kind) => kind switch
    {
        DeadlineKind.Payment => DeadlineKindV1Dto.Payment,
        DeadlineKind.Cancellation => DeadlineKindV1Dto.Cancellation,
        DeadlineKind.Appointment => DeadlineKindV1Dto.Appointment,
        DeadlineKind.Expiry => DeadlineKindV1Dto.Expiry,
        DeadlineKind.Objection => DeadlineKindV1Dto.Objection,
        DeadlineKind.Submission => DeadlineKindV1Dto.Submission,
        DeadlineKind.Other => DeadlineKindV1Dto.Other,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind."),
    };
}

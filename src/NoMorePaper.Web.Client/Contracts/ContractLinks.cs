namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// The routes of the contract pages, relative to the base address; one place for every link to them. Messung, Kündigung
/// and Verlauf are pages of other tracks of M6 (C, E, D) with fixed routes.
/// </summary>
public static class ContractLinks
{
    public const string List = "vertraege";

    public const string New = "vertraege/neu";

    public static string Of(Guid id) => $"vertraege/{id}";

    /// <summary>Enter a meter reading (M6 track C).</summary>
    public static string Reading(Guid id) => $"vertraege/{id}/messung";

    /// <summary>Prepare a cancellation letter (M6 track E).</summary>
    public static string Cancellation(Guid id) => $"vertraege/{id}/kuendigung";

    /// <summary>Price and consumption history (M6 track D).</summary>
    public static string History(Guid id) => $"vertraege/{id}/verlauf";
}

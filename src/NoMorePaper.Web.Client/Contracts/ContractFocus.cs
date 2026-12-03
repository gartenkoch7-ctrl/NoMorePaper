namespace NoMorePaper.Web.Client.Contracts;

/// <summary>
/// Element ids of the contract pages and where focus goes after an action, so a screen reader user lands at a named
/// place instead of at the top of the page. Pure logic.
/// </summary>
public static class ContractFocus
{
    public const string Heading = "ct-heading";

    public const string Retry = "ct-retry";

    public const string Suggestions = "ct-suggestions-heading";

    public const string Mine = "ct-mine-heading";

    public const string Documents = "ct-documents-heading";

    public const string Facts = "ct-facts-heading";

    public const string EditAction = "ct-edit";

    public const string EndAction = "ct-end";

    public const string DeadlineAction = "ct-deadline";

    public const string DeadlineNote = "ct-deadline-note";

    public const string LinkAction = "ct-link";

    public const string LinkPicker = "ct-link-pick";

    /// <summary>The H3 of a suggestion card; it can take focus (tabindex -1).</summary>
    public static string Card(Guid id) => $"ct-card-{id:N}";

    /// <summary>One document of the contract's list, e.g. its "Lösen" button.</summary>
    public static string Document(Guid id) => $"ct-doc-{id:N}";

    /// <summary>
    /// After confirming or discarding a suggestion and the reload of the list: the next suggestion (the one now at its
    /// place, or the previous when it was the last), else the heading of the contracts, where a confirmed one now is.
    /// When the reload failed, "Erneut versuchen".
    /// </summary>
    public static string AfterSuggestion(IReadOnlyList<Guid> suggestions, int formerIndex, bool confirmed, bool loadFailed)
    {
        ArgumentNullException.ThrowIfNull(suggestions);
        if (loadFailed)
        {
            return Retry;
        }

        if (confirmed || suggestions.Count == 0)
        {
            return Mine;
        }

        return Card(suggestions[Math.Clamp(formerIndex, 0, suggestions.Count - 1)]);
    }
}

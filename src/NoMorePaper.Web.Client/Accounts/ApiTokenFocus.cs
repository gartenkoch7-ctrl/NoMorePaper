namespace NoMorePaper.Web.Client.Accounts;

/// <summary>
/// Element ids of the access keys card and where focus goes after an action, so a screen reader user lands
/// at a place that still exists instead of at the top of the page. Pure logic.
/// </summary>
public static class ApiTokenFocus
{
    public const string Heading = "tok-heading";

    public const string Retry = "tok-retry";

    public const string NameField = "tok-name";

    public const string CreatedHeading = "tok-created-heading";

    public const string Copy = "tok-copy";

    public const string Secret = "tok-secret";

    /// <summary>The "Widerrufen" button of a key's row.</summary>
    public static string Revoke(Guid id) => $"tok-revoke-{id:N}";

    /// <summary>
    /// After a key was revoked and the list reloaded: the button of the key that now stands at its place (the
    /// previous one when it was the last), or the name field of the form when no key is left.
    /// </summary>
    public static string AfterRevoke(IReadOnlyList<Guid> before, IReadOnlyList<Guid> after, Guid revoked)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        if (after.Count == 0)
        {
            return NameField;
        }

        var index = before.ToList().IndexOf(revoked);
        return Revoke(after[Math.Clamp(Math.Max(index, 0), 0, after.Count - 1)]);
    }
}

namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>
/// Element ids of the deadlines page and where focus goes after an action, so a screen reader user lands
/// at the same place of the list instead of at the top of the page. Pure logic.
/// </summary>
public static class DeadlineFocus
{
    public const string Heading = "dl-heading";

    public const string Retry = "dl-retry";

    public const string DoneToggle = "dl-done-toggle";

    public const string DoneSection = "dl-done-section";

    public const string ConfirmAction = "confirm";

    public const string DismissAction = "dismiss";

    public const string DoneAction = "done";

    public const string ReopenAction = "reopen";

    public const string EditAction = "edit";

    /// <summary>The H3 (date) of an entry; it can take focus (tabindex -1).</summary>
    public static string Entry(Guid id) => $"dl-h-{id:N}";

    /// <summary>The H2 of a group.</summary>
    public static string Group(DeadlineGroup group) => "dl-group-" + group.ToString().ToLowerInvariant();

    /// <summary>One button of an entry, e.g. "dl-edit-…".</summary>
    public static string Button(string action, Guid id) => $"dl-{action}-{id:N}";

    /// <summary>Id prefix of the fields of an entry's edit form.</summary>
    public static string Form(Guid id) => $"dl-form-{id:N}";

    /// <summary>Where an entry stands on the page: its group and its place in it, or <c>null</c> when it is not shown.</summary>
    public static (DeadlineGroup Group, int Index)? Locate(DeadlineGroups groups, bool showDone, Guid id)
    {
        ArgumentNullException.ThrowIfNull(groups);
        foreach (var group in Shown(showDone))
        {
            var index = IndexOf(groups[group], id);
            if (index >= 0)
            {
                return (group, index);
            }
        }

        return null;
    }

    /// <summary>
    /// After an action and the reload of the list. With <paramref name="followEntry"/> (saved or changed
    /// meanwhile) the entry itself, wherever it went. Otherwise the entry that now stands at its former place
    /// in its former group (the previous one when it was the last); when the group emptied, the H2 of the next
    /// group shown, "Erledigte zeigen", the H2 of the group before, then the H1. When the reload failed,
    /// "Erneut versuchen".
    /// </summary>
    public static string AfterAction(
        DeadlineGroups groups, bool showDone, Guid id, (DeadlineGroup Group, int Index)? former, bool followEntry, bool loadFailed)
    {
        ArgumentNullException.ThrowIfNull(groups);
        if (loadFailed)
        {
            return Retry;
        }

        if ((followEntry || former is null) && Locate(groups, showDone, id) is not null)
        {
            return Entry(id);
        }

        if (former is not { } place)
        {
            return Heading;
        }

        var shown = Shown(showDone).ToList();
        var list = shown.Contains(place.Group) ? groups[place.Group] : [];
        if (list.Count > 0)
        {
            return Entry(list[Math.Clamp(place.Index, 0, list.Count - 1)].Id);
        }

        // Reading order after the emptied group: the next group, the switch "Erledigte zeigen", then back up.
        var next = shown.SkipWhile(group => group != place.Group).Skip(1).Where(group => groups[group].Count > 0).Select(Nullable).FirstOrDefault();
        if (next is { } following)
        {
            return Group(following);
        }

        if (place.Group != DeadlineGroup.Done && groups.Done.Count > 0)
        {
            return DoneToggle;
        }

        var previous = shown.TakeWhile(group => group != place.Group).Where(group => groups[group].Count > 0).Select(Nullable).LastOrDefault();
        return previous is { } before ? Group(before) : Heading;
    }

    private static DeadlineGroup? Nullable(DeadlineGroup group) => group;

    private static IEnumerable<DeadlineGroup> Shown(bool showDone) =>
        showDone ? [.. DeadlineGroups.OpenGroups, DeadlineGroup.Done] : DeadlineGroups.OpenGroups;

    private static int IndexOf(IReadOnlyList<NoMorePaper.Contracts.Deadlines.DeadlineDto> list, Guid id)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }
}

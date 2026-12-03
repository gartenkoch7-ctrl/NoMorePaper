namespace NoMorePaper.Application.Calendar;

/// <summary>
/// What one sync of an account writes and deletes (ADR-0028 "Abgleich"): what should be in the calendar against
/// what was written. New: written only if nothing is there (<see cref="CalendarPrecondition.New"/>); changed:
/// written over the known version (<see cref="CalendarPrecondition.Matching"/>); no longer wanted: deleted. With the
/// calendar's versions (daily) an event that is missing or was changed there is written again. Pure logic.
/// </summary>
/// <param name="Writes">Events to write, in the order of the wanted list.</param>
/// <param name="Deletes">Written events whose deadline no longer belongs in the calendar.</param>
/// <param name="Repairs">How many of the writes are events found missing or changed in the calendar.</param>
public sealed record CalendarSyncPlan(IReadOnlyList<CalendarWrite> Writes, IReadOnlyList<SyncedCalendarEvent> Deletes, int Repairs)
{
    /// <param name="wanted">The events that belong in the calendar now.</param>
    /// <param name="written">The events written before (<see cref="ICalendarStore.EventsAsync"/>).</param>
    /// <param name="remote">The calendar's events with their versions, or <c>null</c> when they were not read.</param>
    /// <param name="format">What else shapes the written events (<see cref="ICalendarClient.EventFormat"/>); a change writes every event again.</param>
    public static CalendarSyncPlan Make(
        IReadOnlyList<CalendarEvent> wanted, IReadOnlyList<SyncedCalendarEvent> written, IReadOnlyList<RemoteCalendarEvent>? remote, string format = "")
    {
        ArgumentNullException.ThrowIfNull(wanted);
        ArgumentNullException.ThrowIfNull(written);
        var known = written.GroupBy(entry => entry.DeadlineId).ToDictionary(group => group.Key, group => group.First());
        var versions = remote?.GroupBy(entry => Key(entry.Href)).ToDictionary(group => group.Key, group => group.First().ETag);
        var writes = new List<CalendarWrite>();
        var keep = new HashSet<Guid>();
        var repairs = 0;
        foreach (var calendarEvent in wanted)
        {
            if (!keep.Add(calendarEvent.DeadlineId))
            {
                continue;
            }

            var hash = CalendarEventHash.Of(calendarEvent, format);
            if (!known.TryGetValue(calendarEvent.DeadlineId, out var before))
            {
                writes.Add(new CalendarWrite(calendarEvent, hash, CalendarPrecondition.New));
            }
            else if (versions is not null && before.ContentHash != CalendarEventHash.Pending && ChangedThere(before, versions))
            {
                // NoMorePaper leads (ADR-0012): what was removed or changed in the calendar is written again.
                writes.Add(new CalendarWrite(calendarEvent, hash, CalendarPrecondition.Always));
                repairs++;
            }
            else if (before.ContentHash != hash)
            {
                // If-Match compares strongly: a weak version would always fail.
                var precondition = before.ETag is { Length: > 0 } etag && !etag.StartsWith("W/", StringComparison.Ordinal)
                    ? CalendarPrecondition.Matching(etag)
                    : CalendarPrecondition.Always;
                writes.Add(new CalendarWrite(calendarEvent, hash, precondition));
            }
        }

        var deletes = known.Values.Where(entry => !keep.Contains(entry.DeadlineId)).OrderBy(entry => entry.DeadlineId).ToList();
        return new CalendarSyncPlan(writes, deletes, repairs);
    }

    // Missing there, or there with another version than the one written. Without a version of either side only
    // "missing" can be told. A pending event (remembered, maybe never written) is written again by its hash anyway.
    private static bool ChangedThere(SyncedCalendarEvent before, Dictionary<string, string?> versions) =>
        !versions.TryGetValue(Key(before.Href), out var etag)
        || (etag is not null && before.ETag is not null && !string.Equals(Bare(etag), Bare(before.ETag), StringComparison.Ordinal));

    // The answer to a write (header) and the list (XML) may quote a version differently or mark it weak.
    private static string Bare(string etag)
    {
        var bare = etag.Trim();
        return (bare.StartsWith("W/", StringComparison.Ordinal) ? bare[2..] : bare).Trim('"');
    }

    // The calendar may answer with another host of the same service or another escaping of the path; the path is
    // what names the event.
    private static string Key(Uri href) => Uri.UnescapeDataString(href.AbsolutePath);
}

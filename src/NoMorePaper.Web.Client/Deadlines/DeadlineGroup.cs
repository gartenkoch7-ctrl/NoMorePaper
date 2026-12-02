namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>The groups of the deadlines page (Stitch 17), in the order they are shown.</summary>
public enum DeadlineGroup
{
    /// <summary>Open and recognized automatically, not confirmed yet.</summary>
    New,

    /// <summary>Open, the due day has gone by; never an appointment or expiry that is past.</summary>
    Overdue,

    /// <summary>Open, due by the coming Sunday (including appointments and expiries that are past).</summary>
    Week,

    /// <summary>Open, due after the coming Sunday.</summary>
    Later,

    /// <summary>Checked off.</summary>
    Done,
}

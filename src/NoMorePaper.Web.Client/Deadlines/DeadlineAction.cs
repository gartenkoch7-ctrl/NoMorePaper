namespace NoMorePaper.Web.Client.Deadlines;

/// <summary>What a button of a deadline entry asks the page to do.</summary>
public enum DeadlineAction
{
    Confirm,

    /// <summary>Opens the question "Frist verwerfen?" in the entry.</summary>
    AskDismiss,

    /// <summary>The question was answered with "Verwerfen".</summary>
    Dismiss,

    CancelDismiss,

    MarkDone,

    Reopen,

    /// <summary>Opens the edit form in the entry.</summary>
    Edit,

    CancelEdit,
}

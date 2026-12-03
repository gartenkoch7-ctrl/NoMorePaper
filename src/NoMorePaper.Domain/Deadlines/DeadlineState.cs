namespace NoMorePaper.Domain.Deadlines;

/// <summary>Where a <see cref="Deadline"/> stands. Whether it is past or overdue is computed, never stored.</summary>
public enum DeadlineState
{
    /// <summary>Still to be done.</summary>
    Open,

    /// <summary>Checked off by somebody who may edit the document; can be reopened.</summary>
    Done,

    /// <summary>
    /// Thrown away as wrongly recognized. Kept, so a new recognition does not bring the same kind and date back.
    /// </summary>
    Dismissed,
}

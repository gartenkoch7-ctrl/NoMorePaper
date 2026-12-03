namespace NoMorePaper.Application.Cancellation;

/// <summary>Which fixed letter template is used (ADR-0029); each has a text file of its own.</summary>
public enum CancellationKind
{
    /// <summary>Ordinary cancellation at the end of the term (ordentliche Kündigung).</summary>
    Ordinary,

    /// <summary>Special cancellation because of an announced price increase (Sonderkündigung).</summary>
    PriceIncrease,

    /// <summary>Cancellation because of moving house (Umzug).</summary>
    Relocation,
}

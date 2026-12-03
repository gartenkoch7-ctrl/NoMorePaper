namespace NoMorePaper.Application.Contracts.Recognition;

/// <summary>What a document is for the contract stage, as the local LLM reads it (M6).</summary>
public enum ContractDocumentKind
{
    /// <summary>Anything else, also advertising and offers of other providers: nothing is taken from it.</summary>
    Other,

    /// <summary>A bill (annual, final or interim): period, consumption, meter values, prices.</summary>
    Bill,

    /// <summary>A letter announcing new prices from a day on: may raise a price increase.</summary>
    PriceChange,

    /// <summary>A contract, its confirmation or a prepayment plan.</summary>
    Contract,
}

using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Supply;

/// <summary>What a note about a contract is about (M6 track G); serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ContractAlertKindDto>))]
public enum ContractAlertKindDto
{
    /// <summary>A price increase was announced.</summary>
    PriceIncrease,

    /// <summary>A day with far more consumption than usual.</summary>
    HighUsage,

    /// <summary>The prepayment is clearly above the cost of the last bill.</summary>
    PrepaymentTooHigh,

    /// <summary>The prepayment is clearly below the cost of the last bill.</summary>
    PrepaymentTooLow,

    /// <summary>The meter should be read soon.</summary>
    ReadingDue,
}

using System.Text.Json.Serialization;

namespace NoMorePaper.Contracts.Contracts;

/// <summary>Where a contract stands; serialized as its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ContractStateDto>))]
public enum ContractStateDto
{
    /// <summary>Proposed by the recognition; counts once confirmed.</summary>
    Suggested,

    /// <summary>Running.</summary>
    Active,

    /// <summary>Over; kept with its documents and history.</summary>
    Ended,
}

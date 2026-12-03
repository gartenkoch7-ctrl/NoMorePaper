namespace NoMorePaper.Application.Check24;

/// <summary>What the CHECK24 link builder made of a <see cref="HandoffRequest"/>.</summary>
public enum HandoffOutcome
{
    /// <summary>The comparison opens filled in with commodity, yearly consumption in kWh and postcode.</summary>
    Prefilled,

    /// <summary>Consumption or postcode is missing: only the empty comparison opens, the values are entered there by hand.</summary>
    Fallback,

    /// <summary>Water and district heating have no comparison: there is no link.</summary>
    NoComparison,

    /// <summary>A value is given but not valid (see <see cref="HandoffLink.Problem"/>): there is no link.</summary>
    Invalid,
}

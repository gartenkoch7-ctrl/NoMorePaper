namespace NoMorePaper.Application.Cancellation;

/// <summary>
/// A postal address as it is written on a letter. Personal data: stored encrypted per account (ADR-0015) and never logged;
/// <see cref="ToString"/> hides the values so a stray log argument cannot leak them.
/// </summary>
public sealed record PostalAddress(string Name, string Street, string PostalCode, string City)
{
    /// <summary>Longest value of any field but the postcode; the form's <c>maxlength</c> and the API's limit.</summary>
    public const int MaxLength = 100;

    /// <summary>Longest postcode kept.</summary>
    public const int MaxPostalCodeLength = 10;

    /// <summary>Whether every field is within its limit.</summary>
    public bool IsWithinLimits =>
        Name.Length <= MaxLength && Street.Length <= MaxLength && City.Length <= MaxLength && PostalCode.Length <= MaxPostalCodeLength;

    /// <summary>Whether no field has a value.</summary>
    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Street) && string.IsNullOrWhiteSpace(PostalCode) && string.IsNullOrWhiteSpace(City);

    public override string ToString() => nameof(PostalAddress);
}

using Xunit;

namespace NoMorePaper.Server.Tests.Integration;

/// <summary>
/// Tests that compare household-wide numbers run alone: another test's upload or trash in between would change
/// the numbers they compare.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HouseholdWideCounts
{
    public const string Name = "Household-wide counts";
}

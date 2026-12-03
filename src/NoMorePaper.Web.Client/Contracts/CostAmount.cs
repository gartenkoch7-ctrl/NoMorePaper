namespace NoMorePaper.Web.Client.Contracts;

/// <summary>One amount of the cost table: all lines of a cell in one currency.</summary>
public sealed record CostAmount(decimal Value, string Currency);

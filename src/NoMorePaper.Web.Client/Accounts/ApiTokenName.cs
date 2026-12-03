namespace NoMorePaper.Web.Client.Accounts;

/// <summary>The first check of the name of an access key (1 to 60 characters, not blank); the server decides in the end.</summary>
public static class ApiTokenName
{
    public const int MaxLength = 60;

    /// <summary>The name as it is sent: without the blanks around it.</summary>
    public static string Clean(string? name) => (name ?? string.Empty).Trim();

    public static bool IsValid(string? name)
    {
        var clean = Clean(name);
        return clean.Length is > 0 and <= MaxLength;
    }
}

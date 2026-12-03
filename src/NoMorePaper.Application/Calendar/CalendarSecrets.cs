using System.Text.Json;
using NoMorePaper.Application.Security;

namespace NoMorePaper.Application.Calendar;

/// <summary>
/// Apple ID and app-specific password as one secret (<see cref="SecretPurposes.CalendarPassword"/>): neither is
/// stored on its own, so the Apple ID never appears in plain text either.
/// </summary>
public sealed class CalendarSecrets(ISecretProtector protector)
{
    /// <summary>Encrypts both together.</summary>
    public byte[] Protect(CalendarCredentials credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);
        return protector.Protect(SecretPurposes.CalendarPassword, JsonSerializer.Serialize(new Stored(credentials.AppleId, credentials.AppPassword)));
    }

    /// <exception cref="SecretUnreadableException">It cannot be decrypted or is no stored pair; it has to be entered again.</exception>
    public CalendarCredentials Read(byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        var plain = protector.Unprotect(SecretPurposes.CalendarPassword, secret);
        Stored? stored;
        try
        {
            stored = JsonSerializer.Deserialize<Stored>(plain);
        }
        catch (JsonException exception)
        {
            // The message of the exception could quote the text; only its type matters.
            throw new SecretUnreadableException("The stored calendar secret is damaged.", exception);
        }

        return stored is { AppleId: { Length: > 0 } appleId, AppPassword: { Length: > 0 } password }
            ? new CalendarCredentials(appleId, password)
            : throw new SecretUnreadableException("The stored calendar secret is incomplete.");
    }

    private sealed record Stored(string? AppleId, string? AppPassword)
    {
        public override string ToString() => nameof(Stored);
    }
}

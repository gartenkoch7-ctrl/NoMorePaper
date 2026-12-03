using NoMorePaper.Application.Security;

namespace NoMorePaper.Application.Supply.Readings.HomeAssistant;

/// <summary>The Home Assistant access token, encrypted with Data Protection (<see cref="SecretPurposes.HaToken"/>, ADR-0015); never stored or logged in plain text.</summary>
public sealed class HaSourceSecrets(ISecretProtector protector)
{
    public byte[] Protect(string accessToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(accessToken);
        return protector.Protect(SecretPurposes.HaToken, accessToken);
    }

    /// <exception cref="SecretUnreadableException">It cannot be decrypted; it has to be entered again.</exception>
    public string Read(byte[] secret)
    {
        ArgumentNullException.ThrowIfNull(secret);
        return protector.Unprotect(SecretPurposes.HaToken, secret);
    }
}

using System.Text;
using NoMorePaper.Application.Security;

namespace NoMorePaper.Application.Tests.Calendar;

/// <summary>"Encrypts" by prefixing the purpose, so a test can see what was stored; another purpose cannot read it.</summary>
internal sealed class PlainSecrets : ISecretProtector
{
    public byte[] Protect(string purpose, string secret) => Encoding.UTF8.GetBytes(purpose + "|" + secret);

    public string Unprotect(string purpose, byte[] data)
    {
        var text = Encoding.UTF8.GetString(data);
        return text.StartsWith(purpose + "|", StringComparison.Ordinal)
            ? text[(purpose.Length + 1)..]
            : throw new SecretUnreadableException("Other purpose or damaged.");
    }
}

using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace FSS.Infrastructure.Security;

[SupportedOSPlatform("windows")]
public static class DpapiSecretProtector
{
    public static string Protect(string plainText)
    {
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.LocalMachine);
        return Convert.ToBase64String(protectedBytes);
    }

    public static string Unprotect(string cipherText)
    {
        var protectedBytes = Convert.FromBase64String(cipherText);
        var bytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.LocalMachine);
        return Encoding.UTF8.GetString(bytes);
    }
}

using System.Security.Cryptography;
using System.Text;

namespace GuestStayPortal.Web.Shared.Security;

/// <summary>Opaque session token: the client keeps the token, the database only its hash.</summary>
public static class SessionToken
{
    public static (string Token, string Hash) Create()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return (token, HashOf(token));
    }

    public static string HashOf(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

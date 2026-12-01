using System.Security.Cryptography;
using System.Text;

namespace GuestStayPortal.Web.Modules.Services.Domain;

public static class TermsDigest
{
    /// <summary>Unicode FormC, line endings as \n, no surrounding whitespace. What is stored is what is hashed.</summary>
    public static string Normalize(string? text) =>
        (text ?? "").Normalize(NormalizationForm.FormC).Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    public static string Sha256Hex(string normalizedText) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedText)));
}

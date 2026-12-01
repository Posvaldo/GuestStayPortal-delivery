using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Konscious.Security.Cryptography;

namespace GuestStayPortal.Web.Modules.Auth.Domain;

/// <summary>
/// Argon2id password hashing. The encoded text carries its own parameters, so they can be
/// raised later without invalidating existing hashes.
/// </summary>
public static class PasswordHasher
{
    private const int MemoryKib = 19456;
    private const int Iterations = 2;
    private const int Parallelism = 1;
    private const int SaltBytes = 16;
    private const int HashBytes = 32;
    private const int MaxMemoryKib = 1024 * 1024;
    private const int MaxIterations = 16;
    private const int MaxParallelism = 16;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Derive(password, salt, MemoryKib, Iterations, Parallelism, HashBytes);
        return $"$argon2id$v=19$m={MemoryKib},t={Iterations},p={Parallelism}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    /// <summary>Never throws: a malformed or foreign hash simply does not verify.</summary>
    public static bool Verify(string password, string encoded)
    {
        var parts = encoded.Split('$');
        if (parts.Length != 6 || parts[0].Length != 0 || parts[1] != "argon2id" || parts[2] != "v=19")
        {
            return false;
        }

        var parameters = parts[3].Split(',');
        if (parameters.Length != 3
            || !TryParameter(parameters[0], "m=", MaxMemoryKib, out var memory)
            || !TryParameter(parameters[1], "t=", MaxIterations, out var iterations)
            || !TryParameter(parameters[2], "p=", MaxParallelism, out var parallelism))
        {
            return false;
        }

        var salt = new byte[parts[4].Length];
        var expected = new byte[parts[5].Length];
        if (!Convert.TryFromBase64String(parts[4], salt, out var saltLength)
            || !Convert.TryFromBase64String(parts[5], expected, out var hashLength)
            || saltLength < 8
            || hashLength < 16)
        {
            return false;
        }

        var actual = Derive(password, salt[..saltLength], memory, iterations, parallelism, hashLength);
        return CryptographicOperations.FixedTimeEquals(actual, expected.AsSpan(0, hashLength));
    }

    private static bool TryParameter(string text, string prefix, int max, out int value)
    {
        value = 0;
        return text.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out value)
            && value >= 1
            && value <= max;
    }

    private static byte[] Derive(string password, byte[] salt, int memoryKib, int iterations, int parallelism, int length)
    {
        using var argon = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            MemorySize = memoryKib,
            Iterations = iterations,
            DegreeOfParallelism = parallelism,
        };
        return argon.GetBytes(length);
    }
}

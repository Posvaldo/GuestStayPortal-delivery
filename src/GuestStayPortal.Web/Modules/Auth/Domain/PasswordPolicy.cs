namespace GuestStayPortal.Web.Modules.Auth.Domain;

/// <summary>Length only (NIST 800-63B): no composition rules. The cap keeps Argon2id from hashing megabytes.</summary>
public static class PasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    /// <summary>Null when the password is acceptable, otherwise the message to show.</summary>
    public static string? Check(string password) => password.Length switch
    {
        < MinLength => $"La contraseña debe tener al menos {MinLength} caracteres.",
        > MaxLength => $"La contraseña no puede pasar de {MaxLength} caracteres.",
        _ => null,
    };
}

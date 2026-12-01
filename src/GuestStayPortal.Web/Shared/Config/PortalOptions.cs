using System.ComponentModel.DataAnnotations;

using Microsoft.Extensions.Configuration;

namespace GuestStayPortal.Web.Shared.Config;

// Validation messages name the configuration key and the rule, never the value.

public sealed class ConnectionStringsOptions
{
    public const string Section = "ConnectionStrings";

    [Required(ErrorMessage = "ConnectionStrings:Default is required.")]
    public string Default { get; set; } = "";
}

public sealed class AppOptions
{
    public const string Section = "App";

    [Required(ErrorMessage = "App:BaseUrl is required.")]
    [Url(ErrorMessage = "App:BaseUrl must be an absolute http(s) URL.")]
    public string BaseUrl { get; set; } = "";
}

public sealed class SecurityOptions
{
    public const string Section = "Security";
    public const int MinSecretLength = 32;

    [Required(ErrorMessage = "Security:SessionSecret is required.")]
    [MinLength(MinSecretLength, ErrorMessage = "Security:SessionSecret must have at least 32 characters.")]
    public string SessionSecret { get; set; } = "";

    [Required(ErrorMessage = "Security:AccessHmacSecret is required.")]
    [MinLength(MinSecretLength, ErrorMessage = "Security:AccessHmacSecret must have at least 32 characters.")]
    public string AccessHmacSecret { get; set; } = "";

    [Required(ErrorMessage = "Security:JobsSecret is required.")]
    [MinLength(MinSecretLength, ErrorMessage = "Security:JobsSecret must have at least 32 characters.")]
    public string JobsSecret { get; set; } = "";
}

/// <summary>Only used on the first start to create the initial administrator.</summary>
public sealed class AdminBootstrapOptions
{
    public const string Section = "Admin";

    // An empty value means "not configured", as left by the example files.
    [ConfigurationKeyName("BootstrapEmail")]
    [RegularExpression(@"\s*[^@\s]+@[^@\s]+\s*", ErrorMessage = "Admin:BootstrapEmail must be an email address.")]
    public string? Email { get; set; }

    [ConfigurationKeyName("BootstrapPassword")]
    public string? Password { get; set; }

    /// <summary>
    /// Emergency exit when the email reset is not available: if an administrator with <c>BootstrapEmail</c> exists,
    /// its password becomes <c>BootstrapPassword</c> at startup. Remove it from the configuration afterwards.
    /// </summary>
    [ConfigurationKeyName("ForcePasswordReset")]
    public bool ForcePasswordReset { get; set; }
}

/// <summary>Admin session and login rate limit (Diseño v1 §14). Shares the <c>Admin</c> section.</summary>
public sealed class AdminSessionOptions
{
    public const string Section = "Admin";

    [Range(1, 24, ErrorMessage = "Admin:SessionHours must be between 1 and 24.")]
    public int SessionHours { get; set; } = 8;

    [Range(5, 240, ErrorMessage = "Admin:SessionIdleMinutes must be between 5 and 240.")]
    public int SessionIdleMinutes { get; set; } = 30;

    [Range(1, 90, ErrorMessage = "Admin:RememberDays must be between 1 and 90.")]
    public int RememberDays { get; set; } = 30;

    [Range(3, 20, ErrorMessage = "Admin:LoginMaxFailures must be between 3 and 20.")]
    public int LoginMaxFailures { get; set; } = 5;

    [Range(1, 120, ErrorMessage = "Admin:LoginWindowMinutes must be between 1 and 120.")]
    public int LoginWindowMinutes { get; set; } = 15;
}

/// <summary>Guest session and access rate limit (Diseño v1 §14).</summary>
public sealed class GuestAccessOptions
{
    public const string Section = "GuestAccess";

    [Range(1, 24, ErrorMessage = "GuestAccess:SessionHours must be between 1 and 24.")]
    public int SessionHours { get; set; } = 12;

    [Range(3, 50, ErrorMessage = "GuestAccess:MaxFailuresPerIdentifier must be between 3 and 50.")]
    public int MaxFailuresPerIdentifier { get; set; } = 5;

    [Range(10, 1000, ErrorMessage = "GuestAccess:MaxFailuresPerProperty must be between 10 and 1000.")]
    public int MaxFailuresPerProperty { get; set; } = 100;

    [Range(1, 120, ErrorMessage = "GuestAccess:WindowMinutes must be between 1 and 120.")]
    public int WindowMinutes { get; set; } = 15;
}

/// <summary>Pending orders (Diseño v1 §14: they expire after 30 minutes).</summary>
public sealed class OrdersOptions
{
    public const string Section = "Orders";

    [Range(5, 1440, ErrorMessage = "Orders:PendingMinutes must be between 5 and 1440.")]
    public int PendingMinutes { get; set; } = 30;
}

public sealed class PayPalOptions : IValidatableObject
{
    public const string Section = "PayPal";

    [Required(ErrorMessage = "PayPal:Env is required.")]
    [AllowedValues("sandbox", "live", ErrorMessage = "PayPal:Env must be 'sandbox' or 'live'.")]
    public string Env { get; set; } = "";

    [Required(ErrorMessage = "PayPal:ClientId is required.")]
    public string ClientId { get; set; } = "";

    [Required(ErrorMessage = "PayPal:ClientSecret is required.")]
    public string ClientSecret { get; set; } = "";

    // Filled in after the webhook is registered; only required in live.
    public string WebhookId { get; set; } = "";

    public string ApiBaseUrl => Env == "live" ? "https://api-m.paypal.com" : "https://api-m.sandbox.paypal.com";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Env == "live" && string.IsNullOrWhiteSpace(WebhookId))
        {
            yield return new ValidationResult("PayPal:WebhookId is required when PayPal:Env is 'live'.", [nameof(WebhookId)]);
        }
    }
}

public sealed class ResendOptions
{
    public const string Section = "Resend";

    [Required(ErrorMessage = "Resend:ApiKey is required.")]
    public string ApiKey { get; set; } = "";

    [Required(ErrorMessage = "Resend:From is required.")]
    public string From { get; set; } = "";
}

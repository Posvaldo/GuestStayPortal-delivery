using GuestStayPortal.Web.Modules.Services.Domain;

namespace GuestStayPortal.Web.Modules.Services;

/// <summary>The limit of one electricity contribution, for the modules that take the amount from a guest.</summary>
public static class ElectricityAmount
{
    /// <summary>Null when the amount is valid (greater than 0, at most 2 decimals, up to the maximum); otherwise the message.</summary>
    public static string? Validate(decimal amount) => ServiceRules.ValidateElectricityAmount(amount);
}

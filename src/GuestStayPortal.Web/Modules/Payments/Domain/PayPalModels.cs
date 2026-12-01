namespace GuestStayPortal.Web.Modules.Payments.Domain;

/// <summary>One purchase unit of a PayPal order; ReferenceId is our order id.</summary>
public sealed record PayPalUnit(
    string ReferenceId, string? CustomId, decimal Amount, string Currency, string? CaptureId, string? CaptureStatus);

public sealed record PayPalOrder(string Id, string Status, IReadOnlyList<PayPalUnit> Units);

/// <summary>What is sent to PayPal when creating the order: one unit per portal order.</summary>
public sealed record PayPalUnitRequest(Guid OrderId, decimal Amount);

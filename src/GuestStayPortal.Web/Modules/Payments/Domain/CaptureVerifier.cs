namespace GuestStayPortal.Web.Modules.Payments.Domain;

public abstract record CaptureVerdict
{
    public sealed record Ok : CaptureVerdict;

    /// <summary>PayPal's data contradicts what we expect or the payment is dead; never mark paid.</summary>
    public sealed record Mismatch(string Reason) : CaptureVerdict;

    /// <summary>Nothing wrong yet, but the money is not captured; retry later.</summary>
    public sealed record Incomplete : CaptureVerdict;
}

/// <summary>Pure check of a PayPal order against what the portal expects to charge (order id -> amount).</summary>
public static class CaptureVerifier
{
    private const string Usd = "USD";

    public static CaptureVerdict Verify(PayPalOrder paypal, IReadOnlyDictionary<Guid, decimal> expected)
    {
        if (expected.Count == 0)
            return new CaptureVerdict.Mismatch("Nothing to charge.");

        var seen = new HashSet<Guid>();
        foreach (var unit in paypal.Units)
        {
            if (!Guid.TryParse(unit.ReferenceId, out var id) || !expected.TryGetValue(id, out var amount))
                return new CaptureVerdict.Mismatch($"Unexpected unit '{unit.ReferenceId}'.");
            if (unit.CustomId != unit.ReferenceId) // we send both with the order id; PayPal echoes them
                return new CaptureVerdict.Mismatch($"Custom id does not match '{unit.ReferenceId}'.");
            if (!seen.Add(id))
                return new CaptureVerdict.Mismatch($"Duplicate unit '{unit.ReferenceId}'.");
            if (unit.Amount != amount)
                return new CaptureVerdict.Mismatch($"Amount {unit.Amount} for '{unit.ReferenceId}', expected {amount}.");
            if (unit.Currency != Usd)
                return new CaptureVerdict.Mismatch($"Currency {unit.Currency} for '{unit.ReferenceId}', expected {Usd}.");
        }
        if (seen.Count != expected.Count)
            return new CaptureVerdict.Mismatch("Missing unit(s).");

        switch (paypal.Status)
        {
            case "COMPLETED":
                break;
            case "APPROVED" or "PAYER_ACTION_REQUIRED" or "CREATED" or "SAVED":
                return new CaptureVerdict.Incomplete();
            default:
                return new CaptureVerdict.Mismatch($"Order status {paypal.Status}.");
        }

        var pending = false;
        foreach (var unit in paypal.Units)
        {
            if (unit.CaptureId is null)
                return new CaptureVerdict.Mismatch($"No capture for '{unit.ReferenceId}'.");
            if (unit.CaptureStatus == "PENDING") pending = true;
            else if (unit.CaptureStatus != "COMPLETED")
                return new CaptureVerdict.Mismatch($"Capture status {unit.CaptureStatus} for '{unit.ReferenceId}'.");
        }
        return pending ? new CaptureVerdict.Incomplete() : new CaptureVerdict.Ok();
    }
}

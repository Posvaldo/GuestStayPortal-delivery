using System.Security.Cryptography;

using GuestStayPortal.Web.Modules.GuestAccess.Web;
using GuestStayPortal.Web.Modules.Orders;
using GuestStayPortal.Web.Modules.Payments;
using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Modules.Properties.Domain;
using GuestStayPortal.Web.Modules.Reservations;
using GuestStayPortal.Web.Shared.Config;
using GuestStayPortal.Web.Shared.Database.Entities;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace GuestStayPortal.Web.Pages.Guest;

/// <summary>"Confirma tu pedido" (step 2) for the orders just created, or "Listo" (step 3) once they are paid.</summary>
public class OrdersModel(
    IOrderService orders,
    IReservationService reservations,
    IPropertyService properties,
    IPaymentService payments,
    IOptions<PayPalOptions> paypal,
    ILogger<OrdersModel> logger) : PageModel
{
    private const int MaxOrders = 10;

    [BindProperty(SupportsGet = true, Name = "o")]
    public List<Guid> Ids { get; set; } = [];

    public IReadOnlyList<OrderDto> Orders { get; private set; } = [];

    public string PublicCode { get; private set; } = "";

    public string Timezone { get; private set; } = "";

    public string FirstName { get; private set; } = "";

    /// <summary>Chat with the host; null when the property has no usable WhatsApp number.</summary>
    public string? WhatsAppUrl { get; private set; }

    public bool AllPaid => Orders.All(o => o.Status == OrderStatus.Paid);

    /// <summary>Orders that still count: paid, or pending and not expired.</summary>
    public IEnumerable<OrderDto> Active => Orders.Where(o => o.Status == OrderStatus.Paid || (o.Status == OrderStatus.PendingPayment && !o.IsExpired));

    public decimal Total => Active.Sum(o => o.Total);

    public DateTimeOffset? ReservedUntil =>
        Orders.Where(o => o.Status == OrderStatus.PendingPayment && !o.IsExpired).Select(o => (DateTimeOffset?)o.ExpiresAt).Min();

    /// <summary>What each order's payment is doing beyond pending or paid (see <see cref="PaymentState"/>).</summary>
    public IReadOnlyDictionary<Guid, PaymentState> States { get; private set; } = new Dictionary<Guid, PaymentState>();

    /// <summary>A pending order has a payment whose outcome is not confirmed yet.</summary>
    public bool HasVerifying => PendingWith(PaymentState.Verifying);

    /// <summary>A pending order has a payment that failed verification: only the host can resolve it.</summary>
    public bool HasDeclined => PendingWith(PaymentState.Declined);

    private bool PendingWith(PaymentState state) =>
        Orders.Any(o => o.Status == OrderStatus.PendingPayment && States.GetValueOrDefault(o.Id) == state);

    /// <summary>Orders the guest can still pay now: pending, not expired, and with no payment in doubt (that would be charged twice).</summary>
    public IReadOnlyList<Guid> PayableIds => Orders
        .Where(o => o.Status == OrderStatus.PendingPayment && !o.IsExpired && States.GetValueOrDefault(o.Id) == PaymentState.None)
        .Select(o => o.Id)
        .ToList();

    public bool CanPay => PayableIds.Count > 0;

    // The SDK loads scripts, frames and images from several PayPal and paypalobjects subdomains (www, sandbox, c, t...).
    private const string PayPalHosts = "https://*.paypal.com https://*.paypalobjects.com";

    /// <summary>Per-request CSP nonce; only set when the PayPal buttons are shown.</summary>
    public string Nonce { get; private set; } = "";

    public string PayPalSdkUrl =>
        $"https://www.{(paypal.Value.Env == "live" ? "" : "sandbox.")}paypal.com/sdk/js?client-id={Uri.EscapeDataString(paypal.Value.ClientId)}&currency=USD&intent=capture&components=buttons&disable-funding=credit,paylater";

    public async Task<IActionResult> OnGetAsync(string publicCode, CancellationToken ct)
    {
        PublicCode = publicCode;
        var reservationId = User.GetReservationId();

        var ids = Ids.Distinct().Take(MaxOrders).ToList();
        try
        {
            await payments.ReconcileAsync(reservationId, ids, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Best-effort refresh: whatever fails here (PayPal, database), the page still loads; the next visit tries again.
            logger.LogWarning(ex, "Could not reconcile payments for the orders page");
        }

        // Only the guest's own reservation: another guest's order id is just "not found".
        var found = new List<OrderDto>();
        foreach (var id in ids)
        {
            if (await orders.GetAsync(reservationId, id, ct) is { } order)
            {
                found.Add(order);
            }
        }

        if (found.Count == 0)
        {
            return NotFound();
        }

        try
        {
            States = await payments.GetStatesAsync(reservationId, found.Select(o => o.Id).ToList(), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Without it the page falls back to the plain pending/paid view; the server still refuses a second payment.
            logger.LogWarning(ex, "Could not read the payment state for the orders page");
        }

        Orders = found;
        if (CanPay)
        {
            Nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            Response.Headers.ContentSecurityPolicy =
                $"default-src 'self'; script-src 'self' 'nonce-{Nonce}' {PayPalHosts}; "
                + $"frame-src {PayPalHosts}; "
                + $"connect-src 'self' {PayPalHosts}; " // *.paypal.com covers www, sandbox and api-m
                + $"img-src 'self' data: {PayPalHosts}; "
                // The layout loads the Outfit font from Google Fonts.
                + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; "
                + "base-uri 'self'; form-action 'self'";
        }

        var property = await properties.GetAsync(ct);
        var reservation = await reservations.GetAsync(reservationId, ct);
        Timezone = property?.Timezone ?? "";
        FirstName = reservation?.GuestFirstName ?? "";
        WhatsAppUrl = WhatsAppLink.Build(property?.WhatsappPhone, FirstName, reservation?.ConfirmationCode ?? "");
        return Page();
    }
}

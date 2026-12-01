using System.Globalization;
using System.Text;

namespace GuestStayPortal.Web.Modules.Notifications.Domain;

/// <summary>Plain-text Spanish emails for the host (the panel is Spanish-only). Pure: no I/O.</summary>
public static class EmailComposer
{
    private const int MaxSubject = 120;
    private const int MaxField = 60;

    public static (string Subject, string Body) Compose(NotificationContent content)
    {
        var property = Clean(content.PropertyName);
        var code = Clean(content.ReservationCode);
        var guest = Clean(content.GuestFirstName);
        var service = Clean(content.ServiceName);

        var (title, what) = content.EventType switch
        {
            NotificationEvents.PaymentCaptured => ("Pago recibido", "Se recibió y verificó un pago."),
            NotificationEvents.PaymentDuplicate => ("Cobro duplicado", "PayPal cobró dos veces el mismo servicio. Hay que reembolsar uno a mano en PayPal."),
            NotificationEvents.PaymentUncertain => ("Pago en verificación", "Un pago quedó sin confirmar. Se resuelve solo al reabrir el pedido; revisa PayPal si no."),
            NotificationEvents.WebhookDispute => ("Disputa o reversión", "PayPal avisó de una disputa o reversión. No se cambió ningún pedido; revísalo en PayPal."),
            _ => throw new ArgumentOutOfRangeException(nameof(content), content.EventType, "Unknown notification event."),
        };

        var subject = $"{title} · {code} · {property}";
        if (subject.Length > MaxSubject)
        {
            subject = subject[..MaxSubject];
        }

        var body = new StringBuilder();
        body.AppendLine(what).AppendLine();
        body.AppendLine($"Propiedad: {property}");
        body.AppendLine($"Reserva: {code}");
        if (guest.Length > 0)
        {
            body.AppendLine($"Huésped: {guest}");
        }

        if (service.Length > 0)
        {
            body.AppendLine($"Servicio: {service}");
        }

        if (content.Amount is { } amount)
        {
            body.AppendLine($"Importe: US${amount.ToString("0.00", CultureInfo.InvariantCulture)}");
        }

        return (subject, body.ToString().TrimEnd());
    }

    /// <summary>One line, no control characters, bounded: nothing a guest typed can add a header or a line.</summary>
    private static string Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            sb.Append(char.IsControl(ch) ? ' ' : ch);
        }

        var clean = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return clean.Length <= MaxField ? clean : clean[..MaxField];
    }
}

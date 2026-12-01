namespace GuestStayPortal.Web.Modules.Properties.Domain;

public static class WhatsAppLink
{
    private const int MinDigits = 8;
    private const int MaxDigits = 15;

    /// <summary>
    /// A <c>wa.me</c> chat link to the host with a prefilled greeting, or null when there is no usable number
    /// (anything but digits is dropped; fewer than 8 or more than 15 digits is not a phone number).
    /// </summary>
    public static string? Build(string? phone, string guestFirstName, string reservationCode)
    {
        var digits = new string((phone ?? "").Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < MinDigits or > MaxDigits)
        {
            return null;
        }

        var text = Uri.EscapeDataString($"Hola, soy {guestFirstName}, reserva {reservationCode}.");
        return $"https://wa.me/{digits}?text={text}";
    }
}

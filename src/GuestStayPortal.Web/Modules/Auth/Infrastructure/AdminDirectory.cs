using GuestStayPortal.Web.Shared.Database;
using GuestStayPortal.Web.Shared.Errors;

using Microsoft.EntityFrameworkCore;

namespace GuestStayPortal.Web.Modules.Auth.Infrastructure;

internal sealed class AdminDirectory(PortalDbContext db) : IAdminDirectory
{
    public async Task<IReadOnlyList<AdminContact>> ListAsync(CancellationToken ct) =>
        await db.AdminUsers.AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.Email)
            .Select(a => new AdminContact(a.Id, a.Email, a.NotificationEmail, a.NotificationCc))
            .ToListAsync(ct);

    public async Task<AdminContact?> GetAsync(Guid adminUserId, CancellationToken ct) =>
        await db.AdminUsers.AsNoTracking()
            .Where(a => a.Id == adminUserId)
            .Select(a => new AdminContact(a.Id, a.Email, a.NotificationEmail, a.NotificationCc))
            .SingleOrDefaultAsync(ct);

    public async Task SetNotificationContactAsync(Guid adminUserId, string? notificationEmail, string? notificationCc, CancellationToken ct)
    {
        var email = NormalizeOne(notificationEmail, "NotificationEmail");
        var cc = NormalizeList(notificationCc, "NotificationCc");

        var admin = await db.AdminUsers.SingleOrDefaultAsync(a => a.Id == adminUserId, ct);
        if (admin is null)
        {
            return;
        }

        admin.NotificationEmail = email;
        admin.NotificationCc = cc;
        admin.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private static string? NormalizeOne(string? value, string field)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (!IsValidEmail(trimmed))
        {
            throw FieldError(field, "Escribe un correo válido.");
        }

        return trimmed;
    }

    private static string? NormalizeList(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var addresses = value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (addresses.Length == 0)
        {
            return null;
        }

        foreach (var address in addresses)
        {
            if (!IsValidEmail(address))
            {
                throw FieldError(field, $"\"{address}\" no es un correo válido.");
            }
        }

        return string.Join(", ", addresses);
    }

    private static bool IsValidEmail(string value)
    {
        try
        {
            _ = new System.Net.Mail.MailAddress(value);
            return !value.Contains(' ');
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static AppError FieldError(string field, string message) =>
        new(ErrorCode.Validation, "Revisa los datos.", new Dictionary<string, string> { [field] = message });
}

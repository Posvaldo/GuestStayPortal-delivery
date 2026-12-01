namespace GuestStayPortal.Web.Modules.Notifications.Infrastructure;

/// <summary>Account emails to one address. Best effort, like notifications: a failure is logged, never thrown.</summary>
internal sealed class AccountMailer(IEmailSender sender, ILogger<AccountMailer> logger) : IAccountMailer
{
    public Task SendPasswordResetLinkAsync(string to, string link, TimeSpan validFor, CancellationToken ct) =>
        SendAsync(
            to,
            "Restablece tu contraseña",
            $"Pediste restablecer la contraseña del panel de Guest Stay Portal.\n\n{link}\n\n"
            + $"El enlace sirve una vez y caduca en {(int)validFor.TotalMinutes} minutos. "
            + "Si no lo pediste tú, ignora este correo: tu contraseña no cambia.",
            ct);

    public Task SendPasswordChangedAsync(string to, CancellationToken ct) =>
        SendAsync(
            to,
            "Tu contraseña cambió",
            "La contraseña del panel de Guest Stay Portal acaba de cambiar y se cerraron las demás sesiones.\n\n"
            + "Si no fuiste tú, restablécela de inmediato desde «¿Olvidaste tu contraseña?» y revisa tu correo.",
            ct);

    private async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        try
        {
            await sender.SendAsync(to, subject, body, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // The error type is enough to diagnose; its text may carry provider detail.
            logger.LogWarning("Account email '{Subject}' could not be sent: {Error}", subject, ex.GetType().Name);
        }
    }
}

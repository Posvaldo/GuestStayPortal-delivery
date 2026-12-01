namespace GuestStayPortal.Web.Modules.Payments.Infrastructure;

/// <summary>In-memory OAuth token, valid until expiry minus 60 s; one fetch at a time.</summary>
internal sealed class PayPalTokenCache
{
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(60);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile string? _token;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetAsync(
        Func<CancellationToken, Task<(string Token, TimeSpan Lifetime)>> fetch, TimeProvider clock, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var token = _token;
            if (token is null || clock.GetUtcNow() >= _expiresAt)
            {
                var (fresh, lifetime) = await fetch(ct);
                token = fresh;
                _expiresAt = clock.GetUtcNow() + lifetime - Margin;
                _token = token;
            }

            return token;
        }
        finally
        {
            _gate.Release();
        }
    }

    // Only drops the token the failed call used, so a concurrently refreshed one survives.
    public void Invalidate(string used)
    {
        if (_token == used)
            _token = null;
    }
}

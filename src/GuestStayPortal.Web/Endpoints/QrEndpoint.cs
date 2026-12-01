using GuestStayPortal.Web.Modules.Properties;
using GuestStayPortal.Web.Shared.Config;

using Microsoft.Extensions.Options;

using QRCoder;

namespace GuestStayPortal.Web.Endpoints;

/// <summary>
/// The permanent QR of the property (RF-05): opens the public guest page, with no personal data,
/// reservation code or credential inside it. No authentication: the public code is already the
/// de facto secret that protects the guest access page it points to.
/// </summary>
public static class QrEndpoint
{
    public static void Map(WebApplication app) =>
        app.MapGet("/qr/{publicCode}.png", Handle);

    private static async Task<IResult> Handle(
        string publicCode, IPropertyService properties, IOptions<AppOptions> appOptions, CancellationToken ct)
    {
        var property = await properties.GetAsync(ct);
        if (property is null || property.PublicCode != publicCode)
        {
            return Results.NotFound();
        }

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode($"{appOptions.Value.BaseUrl}/p/{publicCode}", QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(10);
        return Results.File(png, "image/png");
    }
}

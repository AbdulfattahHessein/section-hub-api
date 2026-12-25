using System.Text;
using QRCoder;

namespace Application.Common.Attendance;

/// <summary>
/// Renders a payload as an SVG QR inside a data URI, so a client can drop it straight into an
/// &lt;img&gt; without a second authenticated request and without a QR library of its own.
/// </summary>
public static class QrCodes
{
    public static string SvgDataUri(string payload, int pixelsPerModule = 8)
    {
        using var generator = new QRCodeGenerator();
        // Q: a quarter of the symbol can be lost and still decode. A projector in a lecture
        // hall throws glare and the code is often photographed at an angle.
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);

        var svg = new SvgQRCode(data).GetGraphic(pixelsPerModule);

        return "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
    }
}

using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VirGo.Api.Security;

namespace VirGo.Api.Middleware;

/// <summary>
/// 908: la API se publica detrás de CloudFront + AWS WAF. CloudFront agrega X-Origin-Verify con un secreto;
/// si coincide, la petición viene de CloudFront y se toma la IP real del cliente de CloudFront-Viewer-Address
/// (para que el rate limiting siga siendo por cliente y no por nodo de CloudFront). Con RequireOriginVerify,
/// lo que llegue directo a API Gateway sin el secreto se rechaza con 403.
/// </summary>
public sealed class OriginVerifyMiddleware(RequestDelegate next, IOptions<OriginVerifyOptions> options)
{
    public const string HeaderName = "X-Origin-Verify";
    public const string ViewerAddressHeader = "CloudFront-Viewer-Address";

    public async Task InvokeAsync(HttpContext context)
    {
        var settings = options.Value;
        var fromCloudFront = IsTrusted(context.Request.Headers[HeaderName].ToString(), settings.OriginVerifySecret);

        if (fromCloudFront)
        {
            if (TryParseViewerAddress(context.Request.Headers[ViewerAddressHeader].ToString(), out var viewer))
            {
                context.Connection.RemoteIpAddress = viewer;
            }
        }
        else if (settings.RequireOriginVerify && !context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(
                new ProblemDetails { Status = StatusCodes.Status403Forbidden, Title = "Acceso no permitido." },
                options: null,
                contentType: "application/problem+json",
                cancellationToken: context.RequestAborted);
            return;
        }

        // El secreto no debe llegar a controladores ni a logs.
        context.Request.Headers.Remove(HeaderName);
        await next(context);
    }

    /// <summary>Comparación en tiempo constante; sin secreto configurado nada es de confianza.</summary>
    public static bool IsTrusted(string? received, string? secret)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(received))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(secret));
    }

    /// <summary>CloudFront envía "ip:puerto" (IPv4 "203.0.113.10:4123", IPv6 "2001:db8::1:4123").</summary>
    public static bool TryParseViewerAddress(string? value, out IPAddress? address)
    {
        address = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var text = value.Trim();
        var separator = text.LastIndexOf(':');
        if (separator <= 0 || !int.TryParse(text[(separator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _))
        {
            return false;
        }

        var host = text[..separator].Trim('[', ']');
        return IPAddress.TryParse(host, out address);
    }
}

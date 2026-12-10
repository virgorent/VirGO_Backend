namespace VirGo.Api.Security;

/// <summary>908: comprobación de que la petición llegó por CloudFront (y por lo tanto pasó por AWS WAF).</summary>
public sealed class OriginVerifyOptions
{
    public const string SectionName = "Security";

    /// <summary>Si es true, se rechaza con 403 lo que no traiga el encabezado secreto de CloudFront (excepto /health).</summary>
    public bool RequireOriginVerify { get; set; }

    /// <summary>Valor que CloudFront agrega en X-Origin-Verify. Vive en SSM: /virgo/prod/Security/OriginVerifySecret.</summary>
    public string? OriginVerifySecret { get; set; }
}

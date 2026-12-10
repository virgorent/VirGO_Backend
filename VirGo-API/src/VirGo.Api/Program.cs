using System.IO.Compression;
using System.Threading.RateLimiting;
using System.Text;
using System.Text.Json;
using Amazon.Lambda.AspNetCoreServer.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.IdentityModel.Tokens;
using VirGo.Api.Errors;
using VirGo.Api.Middleware;
using VirGo.Api.OpenApi;
using VirGo.Api.Security;
using VirGo.Application.Configuration;
using VirGo.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// En AWS los secretos viven en SSM Parameter Store (SecureString) y se leen al arrancar.
// /virgo/prod/Jwt/SigningKey se convierte en la clave de configuración Jwt:SigningKey.
var parameterPrefix = builder.Configuration["Aws:ParameterPrefix"];
if (!string.IsNullOrWhiteSpace(parameterPrefix))
{
    builder.Configuration.AddSystemsManager(parameterPrefix);
}

if (builder.Environment.IsProduction()
    && !string.Equals(builder.Configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Production requires Persistence:Provider = MongoDb.");
}

// Art. IX.1: logs en JSON; el alcance agrega CorrelationId y, en AWS, el TraceId de X-Ray (902).
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "O";
});

builder.Services.AddAWSLambdaHosting(LambdaEventSource.HttpApi);

// Compresión de respuestas (spec 102). Brotli tiene preferencia sobre Gzip; nivel Fastest para no
// gastar CPU de la Lambda. /api/v1/auth se excluye más abajo porque sus respuestas llevan tokens (BREACH).
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/problem+json"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks();
builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
builder.Services.AddOpenApi(options => options.AddDocumentTransformer<BearerOpenApiTransformer>());

builder.Services
    .AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services
    .AddOptions<OriginVerifyOptions>()
    .Bind(builder.Configuration.GetSection(OriginVerifyOptions.SectionName))
    .Validate(
        options => !options.RequireOriginVerify || !string.IsNullOrWhiteSpace(options.OriginVerifySecret),
        "Security:RequireOriginVerify requires Security:OriginVerifySecret.")
    .ValidateOnStart();
builder.Services
    .AddOptions<CorsOptions>()
    .Bind(builder.Configuration.GetSection("Cors"));
builder.Services
    .AddOptions<RateLimitingOptions>()
    .Bind(builder.Configuration.GetSection("RateLimiting"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddCors(options => options.AddPolicy("MobileAndWeb", policy =>
{
    var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()
    ?? throw new InvalidOperationException("Jwt configuration is required.");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.EventsType = typeof(JwtSessionEvents);
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ClockSkew = TimeSpan.Zero
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddScoped<JwtSessionEvents>();

var rateLimitOptions = builder.Configuration.GetSection("RateLimiting").Get<RateLimitingOptions>()
    ?? new RateLimitingOptions();
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitOptions.PermitLimit,
                Window = TimeSpan.FromSeconds(rateLimitOptions.WindowSeconds),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = rateLimitOptions.WindowSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return ValueTask.CompletedTask;
    };
});

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
// 908: antes del rate limiting, para limitar por la IP real del cliente detrás de CloudFront.
app.UseMiddleware<OriginVerifyMiddleware>();
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase),
    branch => branch.UseResponseCompression());
app.UseExceptionHandler();
app.UseStatusCodePages(async (StatusCodeContext statusContext) =>
{
    var response = statusContext.HttpContext.Response;
    if (response.HasStarted || response.StatusCode is < 400 or >= 600)
    {
        return;
    }

    var problemDetails = new ProblemDetails
    {
        Status = response.StatusCode,
        Title = response.StatusCode == StatusCodes.Status401Unauthorized
            ? "La autenticación es necesaria."
            : "La solicitud no pudo completarse.",
        Instance = statusContext.HttpContext.Request.Path
    };
    problemDetails.Extensions["traceId"] = statusContext.HttpContext.TraceIdentifier;
    response.ContentType = "application/problem+json";
    await response.WriteAsync(JsonSerializer.Serialize(problemDetails));
});
app.UseCors("MobileAndWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
app.MapOpenApi();
app.MapControllers();

app.Run();

public partial class Program;

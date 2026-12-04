using System.Text.RegularExpressions;
using VirGo.Application.Abstractions;
using VirGo.Application.Moderation;

namespace VirGo.Application.Contact;

/// <summary>Mensaje de la pantalla de Ayuda (spec 096). <c>UserId</c> solo cuando hay sesión.</summary>
public sealed record ContactMessage(string Id, string? UserId, string Name, string Email, string Message, DateTime CreatedAt);

public interface IContactRepository
{
    Task AddAsync(ContactMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Límite de envíos por IP y por correo (RF-02). Devuelve false si ya se alcanzó.</summary>
public interface IContactRateLimiter
{
    Task<bool> TryConsumeAsync(string clientIp, string email, CancellationToken cancellationToken = default);
}

public enum ContactOutcomeKind
{
    Created,
    Invalid,
    RateLimited
}

public sealed record ContactOutcome(ContactOutcomeKind Kind, ContactMessage? Message = null, IDictionary<string, string[]>? Errors = null);

public sealed partial class ContactHandler(IContactRepository messages, IContactRateLimiter limiter, IClock clock)
{
    public const int MaxName = 100;
    public const int MaxEmail = 150;
    public const int MinMessage = 10;
    public const int MaxMessage = 1000;

    public async Task<ContactOutcome> HandleAsync(string? userId, string clientIp, string? name, string? email, string? message, CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var cleanName = name?.Trim() ?? string.Empty;
        var cleanEmail = email?.Trim().ToLowerInvariant() ?? string.Empty;
        var cleanMessage = message?.Trim() ?? string.Empty;

        if (cleanName.Length is 0 or > MaxName) errors["name"] = [$"name debe tener entre 1 y {MaxName} caracteres."];
        else TextModeration.Check(errors, "name", cleanName);
        if (cleanEmail.Length > MaxEmail || !EmailPattern().IsMatch(cleanEmail)) errors["email"] = ["email debe ser un correo válido de máximo 150 caracteres."];
        if (cleanMessage.Length is < MinMessage or > MaxMessage) errors["message"] = [$"message debe tener entre {MinMessage} y {MaxMessage} caracteres."];
        else TextModeration.Check(errors, "message", cleanMessage);
        if (errors.Count > 0) return new(ContactOutcomeKind.Invalid, Errors: errors);

        if (!await limiter.TryConsumeAsync(clientIp, cleanEmail, cancellationToken)) return new(ContactOutcomeKind.RateLimited);

        var saved = new ContactMessage(Guid.NewGuid().ToString("D"), userId, cleanName, cleanEmail, cleanMessage, clock.UtcNow);
        await messages.AddAsync(saved, cancellationToken);
        return new(ContactOutcomeKind.Created, saved);
    }

    // Igual que el validador de contactMessages en db/schema.
    [GeneratedRegex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex EmailPattern();
}

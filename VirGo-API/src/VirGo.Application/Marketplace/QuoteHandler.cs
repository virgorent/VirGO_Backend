using System.Globalization;
using VirGo.Application.Abstractions;
using VirGo.Application.Jobs;
using VirGo.Application.Providers;
using VirGo.Domain.Marketplace;

namespace VirGo.Application.Marketplace;

public sealed class QuoteHandler(IVenueRepository venues, IProviderRepository providers, IQuoteRepository quotes, IClock clock, IJobPublisher jobs)
{
    public async Task<QuoteCreationResult> HandleAsync(CreateQuoteCommand command, CancellationToken cancellationToken = default)
    {
        var targetType = command.TargetType.ToLowerInvariant();
        if (targetType is not ("venue" or "provider")
            || !Guid.TryParse(command.TargetId, out _)
            || command.Guests < 1
            || !AllowedEventTypes.Contains(command.EventType, StringComparer.Ordinal)
            || command.RequestedServices.Any(service => string.IsNullOrWhiteSpace(service) || service.Length > 100)
            || command.Message is not null && command.Message.Length > 2000
            || command.EventDate < DateOnly.FromDateTime(clock.UtcNow))
        {
            return new(null, true);
        }

        var venue = targetType == "venue" ? await venues.FindPublishedAsync(command.TargetId, cancellationToken) : null;
        var provider = targetType == "provider" ? await providers.FindPublishedAsync(command.TargetId, cancellationToken) : null;
        if (venue is null && provider is null)
        {
            return new(null, false);
        }

        var now = clock.UtcNow;
        var quote = new Quote
        {
            Id = Guid.NewGuid().ToString("D"),
            ClientId = command.ClientId,
            ClientName = command.ClientName,
            TargetType = targetType,
            TargetId = venue?.Id ?? provider!.Id,
            TargetName = venue?.Name ?? provider!.BusinessName,
            EventId = string.IsNullOrWhiteSpace(command.EventId) ? null : command.EventId,
            EventType = command.EventType.Trim(),
            EventDate = command.EventDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Guests = command.Guests,
            RequestedServices = command.RequestedServices,
            Message = command.Message,
            Status = "sent",
            CreatedAt = now,
            UpdatedAt = now
        };
        await quotes.AddAsync(quote, cancellationToken);
        // 105 RF-07: aviso y push al dueño, fuera de la petición (la cola nunca lanza).
        await jobs.PublishAsync(new JobMessage(JobTypes.QuoteCreated, new Dictionary<string, string>
        {
            ["quoteId"] = quote.Id,
            ["ownerId"] = venue?.OwnerId ?? provider!.UserId
        }), cancellationToken);
        return new(quote, false);
    }

    private static readonly string[] AllowedEventTypes = ["Boda", "XV años", "Cumpleaños", "Corporativo", "Otro"];
}

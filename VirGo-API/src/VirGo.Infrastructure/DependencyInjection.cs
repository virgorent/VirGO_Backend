using VirGo.Application.Safety;
using VirGo.Infrastructure.Safety;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using VirGo.Application.Abstractions;
using VirGo.Application.Configuration;
using VirGo.Infrastructure.Persistence.MongoDb;
using VirGo.Infrastructure.Auth;
using VirGo.Application.Auth;
using VirGo.Application.Marketplace;
using VirGo.Application.Events;
using VirGo.Infrastructure.Caching;
using Amazon.SimpleEmailV2;
using Amazon.SQS;
using Microsoft.Extensions.Logging;
using VirGo.Application.Email;
using VirGo.Application.Jobs;
using VirGo.Infrastructure.Email;
using VirGo.Infrastructure.Jobs;
using VirGo.Application.Push;
using VirGo.Infrastructure.Push;
using VirGo.Application.Contact;
using VirGo.Infrastructure.Contact;
using VirGo.Application.Ai;
using VirGo.Infrastructure.Ai;
using VirGo.Application.Messaging;
using VirGo.Application.Providers;
using Amazon.S3;
using Amazon.Rekognition;
using VirGo.Application.Media;
using VirGo.Infrastructure.Media;

namespace VirGo.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddOptions<PersistenceOptions>()
            .Bind(configuration.GetSection("Persistence"))
            .Validate(
                options => string.Equals(options.Provider, "InMemory", StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(options.Provider, "MongoDb", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrWhiteSpace(options.ConnectionString)),
                "Persistence uses InMemory or MongoDb with a connection string.")
            .ValidateOnStart();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IPasswordHasher, IdentityPasswordHasher>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddScoped<SessionIssuer>();
        services.AddScoped<MfaHandler>();
        services.AddScoped<LoginHandler>();
        services.AddScoped<RefreshHandler>();
        services.AddScoped<RegisterHandler>();
        services.AddScoped<LogoutHandler>();
        services.AddScoped<PasswordRecoveryHandler>();
        services.AddScoped<ChangePasswordHandler>();
        services.AddScoped<DeleteAccountHandler>();
        services.AddScoped<QuoteHandler>();
        services.AddScoped<BookingHandler>();
        services.AddScoped<CreateReviewHandler>();
        services.AddScoped<ReplyReviewHandler>();

        if (!string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<InMemoryUserRepository>();
            services.AddSingleton<IUserRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryUserRepository>());
            services.AddSingleton<ISessionRepository, InMemorySessionRepository>();
            services.AddSingleton<InMemoryPasswordResetRepository>();
            services.AddSingleton<IPasswordResetRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryPasswordResetRepository>());
            services.AddSingleton<InMemoryMfaChallengeRepository>();
            services.AddSingleton<IMfaChallengeRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryMfaChallengeRepository>());
            services.AddSingleton<InMemoryVenueRepository>();
            services.AddSingleton<IVenueRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryVenueRepository>());
            services.AddSingleton<InMemoryVenueAvailabilityRepository>();
            services.AddSingleton<IVenueAvailabilityRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryVenueAvailabilityRepository>());
            services.AddSingleton<InMemoryQuoteRepository>();
            services.AddSingleton<IQuoteRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryQuoteRepository>());
            services.AddSingleton<IQuoteExpiry>(serviceProvider => serviceProvider.GetRequiredService<InMemoryQuoteRepository>());
            services.AddSingleton<InMemoryNoticeRepository>();
            services.AddSingleton<INoticeRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryNoticeRepository>());
            services.AddSingleton<InMemoryBookingRepository>();
            services.AddSingleton<IBookingRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryBookingRepository>());
            services.AddSingleton<InMemoryEventRepository>();
            services.AddSingleton<IEventRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryEventRepository>());
            services.AddSingleton<InMemoryEventGuestRepository>();
            services.AddSingleton<IEventGuestRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryEventGuestRepository>());
            services.AddSingleton<InMemoryEventTaskRepository>();
            services.AddSingleton<IEventTaskRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryEventTaskRepository>());
            services.AddSingleton<IAccountEraser, InMemoryAccountEraser>();
            services.AddSingleton<InMemoryFavoriteRepository>();
            services.AddSingleton<IFavoriteRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryFavoriteRepository>());
            services.AddSingleton<InMemoryFavoriteProviderLookup>();
            services.AddSingleton<IFavoriteProviderLookup>(serviceProvider => serviceProvider.GetRequiredService<InMemoryFavoriteProviderLookup>());
        }
        else
        {
            services.AddSingleton<IUserRepository, MongoUserRepository>();
            services.AddSingleton<ISessionRepository, MongoSessionRepository>();
            services.AddSingleton<IPasswordResetRepository, MongoPasswordResetRepository>();
            services.AddSingleton<IMfaChallengeRepository, MongoMfaChallengeRepository>();
            services.AddSingleton<IVenueRepository, MongoVenueRepository>();
            services.AddSingleton<IVenueAvailabilityRepository, MongoVenueAvailabilityRepository>();
            services.AddSingleton<IQuoteRepository, MongoQuoteRepository>();
            services.AddSingleton<IQuoteExpiry, MongoQuoteExpiry>();
            services.AddSingleton<INoticeRepository, MongoNoticeRepository>();
            services.AddSingleton<IFavoriteRepository, MongoFavoriteRepository>();
            services.AddSingleton<IFavoriteProviderLookup, MongoFavoriteProviderLookup>();
            services.AddSingleton<IBookingRepository, MongoBookingRepository>();
            services.AddSingleton<IEventRepository, MongoEventRepository>();
            services.AddSingleton<IEventGuestRepository, MongoEventGuestRepository>();
            services.AddSingleton<IEventTaskRepository, MongoEventTaskRepository>();
            services.AddSingleton<IAccountEraser, MongoAccountEraser>();
        }

        if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IMongoClient>(serviceProvider =>
            {
                var options = serviceProvider.GetRequiredService<IOptions<PersistenceOptions>>().Value;
                var settings = MongoClientSettings.FromConnectionString(options.ConnectionString!);
                settings.ApplicationName = "VirGo-Api";
                settings.MaxConnectionPoolSize = 10;
                settings.ServerSelectionTimeout = TimeSpan.FromSeconds(10);
                return new MongoClient(settings);
            });

            services.AddSingleton(serviceProvider =>
            {
                var options = serviceProvider.GetRequiredService<IOptions<PersistenceOptions>>().Value;
                return serviceProvider.GetRequiredService<IMongoClient>().GetDatabase(options.DatabaseName);
            });
            services.AddSingleton<IMongoRepositoryFactory, MongoRepositoryFactory>();
        }

        AddConversations(services, configuration);
        AddContact(services, configuration);
        AddCaching(services, configuration);
        AddJobs(services, configuration);
        AddAssistant(services, configuration);
        AddProviders(services, configuration);
        AddMedia(services, configuration);
        AddPush(services, configuration);
        AddSafety(services, configuration);

        return services;
    }

    /// <summary>Job queue, email sender and job handlers. Empty settings fall back to in-memory and logging implementations.</summary>
    private static void AddJobs(IServiceCollection services, IConfiguration configuration)
    {
        var queueUrl = configuration["Jobs:QueueUrl"];
        if (string.IsNullOrWhiteSpace(queueUrl))
        {
            services.AddSingleton<InMemoryJobPublisher>();
            services.AddSingleton<IJobPublisher>(serviceProvider => serviceProvider.GetRequiredService<InMemoryJobPublisher>());
        }
        else
        {
            services.AddSingleton<IAmazonSQS, AmazonSQSClient>();
            services.AddSingleton<IJobPublisher>(serviceProvider => new SqsJobPublisher(
                serviceProvider.GetRequiredService<IAmazonSQS>(),
                queueUrl,
                serviceProvider.GetRequiredService<ILogger<SqsJobPublisher>>()));
        }

        var senderAddress = configuration["Email:SenderAddress"];
        if (string.Equals(configuration["Email:Provider"], "Smtp", StringComparison.OrdinalIgnoreCase))
        {
            var host = configuration["Email:Smtp:Host"] ?? "smtp.gmail.com";
            var port = int.TryParse(configuration["Email:Smtp:Port"], out var parsedPort) ? parsedPort : 587;
            var username = configuration["Email:Smtp:Username"] ?? throw new InvalidOperationException("Email:Smtp:Username is required for SMTP.");
            var appPassword = configuration["Email:Smtp:AppPassword"] ?? throw new InvalidOperationException("Email:Smtp:AppPassword is required for SMTP.");
            if (string.IsNullOrWhiteSpace(senderAddress)) throw new InvalidOperationException("Email:SenderAddress is required for SMTP.");
            services.AddSingleton<IEmailSender>(_ => new SmtpEmailSender(host, port, username, appPassword, senderAddress));
        }
        else if (string.IsNullOrWhiteSpace(senderAddress))
        {
            services.AddSingleton<IEmailSender, LoggingEmailSender>();
        }
        else
        {
            services.AddSingleton<IAmazonSimpleEmailServiceV2, AmazonSimpleEmailServiceV2Client>();
            services.AddSingleton<IEmailSender>(serviceProvider => new SesEmailSender(
                serviceProvider.GetRequiredService<IAmazonSimpleEmailServiceV2>(),
                senderAddress));
        }

        services.AddScoped<IJobHandler, BookingCreatedHandler>();
        services.AddScoped<IJobHandler, EmailSendHandler>();
        services.AddScoped<IJobHandler, QuotesExpireHandler>();
        services.AddScoped<IJobHandler, QuoteCreatedHandler>();
        services.AddScoped<IJobHandler, QuoteAnsweredHandler>();
        services.AddScoped<IJobHandler, PushSendHandler>();
        services.AddScoped<IJobHandler, BookingConfirmedHandler>();
        services.AddScoped<IJobHandler, BookingCancelledHandler>();
        services.AddScoped<JobDispatcher>();
    }

    /// <summary>Asistente con Gemini (spec 906). Sin clave usa un generador apagado; nunca registra la clave.</summary>
    private static void AddAssistant(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AssistantOptions>()
            .Bind(configuration.GetSection("Assistant"))
            .Validate(options => options.MaxOutputTokens is > 0 and <= 2048 && options.DailyLimitPerUser > 0 && options.GlobalDailyLimit > 0,
                "Assistant limits must be positive.")
            .ValidateOnStart();

        var apiKey = configuration["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            services.AddSingleton<IAiTextGenerator, DisabledAiTextGenerator>();
        }
        else
        {
            services.AddSingleton<IAiTextGenerator>(serviceProvider => new GeminiTextGenerator(
                new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
                {
                    BaseAddress = new Uri("https://generativelanguage.googleapis.com/"),
                    Timeout = TimeSpan.FromSeconds(15)
                },
                apiKey.Trim(),
                serviceProvider.GetRequiredService<IOptions<AssistantOptions>>().Value.ModelId,
                serviceProvider.GetRequiredService<ILogger<GeminiTextGenerator>>()));
        }

        services.AddSingleton<IAiUsageLimiter, DistributedAiUsageLimiter>();
        services.AddScoped<AiIdeasHandler>();
        services.AddScoped<AssistantHandler>();
    }

    /// <summary>Chat entre cliente y salón o proveedor (specs 084–089).</summary>
    private static void AddConversations(IServiceCollection services, IConfiguration configuration)
    {
        if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IConversationRepository, MongoConversationRepository>();
        }
        else
        {
            services.AddSingleton<InMemoryConversationRepository>();
            services.AddSingleton<IConversationRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryConversationRepository>());
        }

        services.AddSingleton<IConversationTargetResolver, ConversationTargetResolver>();
    }

    /// <summary>Proveedores, agenda y lectura de reseñas (specs 034–041).</summary>
    private static void AddProviders(IServiceCollection services, IConfiguration configuration)
    {
        if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IProviderRepository, MongoProviderRepository>();
            services.AddSingleton<IGigRepository, MongoGigRepository>();
            services.AddSingleton<MongoReviewRepository>();
            services.AddSingleton<IReviewReader>(serviceProvider => serviceProvider.GetRequiredService<MongoReviewRepository>());
            services.AddSingleton<IReviewRepository>(serviceProvider => serviceProvider.GetRequiredService<MongoReviewRepository>());
        }
        else
        {
            services.AddSingleton<InMemoryProviderRepository>();
            services.AddSingleton<IProviderRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryProviderRepository>());
            services.AddSingleton<InMemoryGigRepository>();
            services.AddSingleton<IGigRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryGigRepository>());
            services.AddSingleton<InMemoryReviewReader>();
            services.AddSingleton<IReviewReader>(serviceProvider => serviceProvider.GetRequiredService<InMemoryReviewReader>());
            services.AddSingleton<IReviewRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryReviewReader>());
        }
    }

    /// <summary>Fotos en S3 (spec 904). Sin bucket: en memoria para desarrollo local; en producción con MongoDB, apagado (503).</summary>
    /// <summary>Denuncias y bloqueos (spec 113).</summary>
    private static void AddSafety(IServiceCollection services, IConfiguration configuration)
    {
        if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IReportRepository, MongoReportRepository>();
            services.AddSingleton<IBlockRepository, MongoBlockRepository>();
        }
        else
        {
            services.AddSingleton<InMemoryReportRepository>();
            services.AddSingleton<IReportRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryReportRepository>());
            services.AddSingleton<InMemoryBlockRepository>();
            services.AddSingleton<IBlockRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryBlockRepository>());
        }
    }

    /// <summary>Notificaciones push con FCM (spec 105). Sin cuenta de servicio, el envío queda apagado.</summary>
    private static void AddPush(IServiceCollection services, IConfiguration configuration)
    {
        if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IDeviceRepository, MongoDeviceRepository>();
        }
        else
        {
            services.AddSingleton<InMemoryDeviceRepository>();
            services.AddSingleton<IDeviceRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryDeviceRepository>());
        }

        var account = FirebaseServiceAccount.TryParse(configuration["Firebase:ServiceAccountJson"]);
        if (account is null)
        {
            services.AddSingleton<IPushSender, DisabledPushSender>();
        }
        else
        {
            services.AddSingleton<IPushSender>(serviceProvider => new FcmPushSender(
                new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = TimeSpan.FromSeconds(8) },
                account,
                serviceProvider.GetRequiredService<IClock>(),
                serviceProvider.GetRequiredService<ILogger<FcmPushSender>>()));
        }

        services.AddScoped<PushDispatcher>();
    }

    private static void AddMedia(IServiceCollection services, IConfiguration configuration)
    {
        var bucket = configuration["Media:Bucket"];
        var baseUrl = configuration["Media:BaseUrl"];
        if (!string.IsNullOrWhiteSpace(bucket) && !string.IsNullOrWhiteSpace(baseUrl))
        {
            services.AddSingleton<IAmazonS3, AmazonS3Client>();
            services.AddSingleton<IMediaStorage>(serviceProvider => new S3MediaStorage(serviceProvider.GetRequiredService<IAmazonS3>(), bucket, baseUrl));
            // 907: moderación con Rekognition sobre el mismo bucket.
            services.AddSingleton<IAmazonRekognition, AmazonRekognitionClient>();
            services.AddSingleton<IImageModerator>(serviceProvider => new RekognitionImageModerator(
                serviceProvider.GetRequiredService<IAmazonRekognition>(),
                bucket,
                serviceProvider.GetRequiredService<ILogger<RekognitionImageModerator>>()));
        }
        else if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IMediaStorage, UnconfiguredMediaStorage>();
            services.AddSingleton<IImageModerator, InMemoryImageModerator>();
        }
        else
        {
            services.AddSingleton<InMemoryMediaStorage>();
            services.AddSingleton<IMediaStorage>(serviceProvider => serviceProvider.GetRequiredService<InMemoryMediaStorage>());
            services.AddSingleton<InMemoryImageModerator>();
            services.AddSingleton<IImageModerator>(serviceProvider => serviceProvider.GetRequiredService<InMemoryImageModerator>());
        }

        services.AddScoped<UploadHandler>();
    }

    /// <summary>Formulario de contacto (spec 096).</summary>
    private static void AddContact(IServiceCollection services, IConfiguration configuration)
    {
        if (string.Equals(configuration["Persistence:Provider"], "MongoDb", StringComparison.OrdinalIgnoreCase))
        {
            services.AddSingleton<IContactRepository, MongoContactRepository>();
        }
        else
        {
            services.AddSingleton<InMemoryContactRepository>();
            services.AddSingleton<IContactRepository>(serviceProvider => serviceProvider.GetRequiredService<InMemoryContactRepository>());
        }

        services.AddSingleton<IContactRateLimiter, DistributedContactRateLimiter>();
        services.AddScoped<ContactHandler>();
    }

    private static void AddCaching(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration["Redis:ConnectionString"];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            services.AddDistributedMemoryCache();
        }
        else
        {
            var redis = StackExchange.Redis.ConfigurationOptions.Parse(connectionString);
            redis.AbortOnConnectFail = false;
            redis.ConnectTimeout = 2000;
            redis.SyncTimeout = 1000;
            redis.AsyncTimeout = 500;
            redis.ConnectRetry = 1;
            services.AddStackExchangeRedisCache(options =>
            {
                options.ConfigurationOptions = redis;
                options.InstanceName = "virgo:";
            });
        }

        services.AddSingleton<ICacheService, DistributedCacheService>();
        services.Decorate<IVenueRepository>((inner, serviceProvider) =>
            new CachedVenueRepository(inner, serviceProvider.GetRequiredService<ICacheService>()));
    }

    private sealed class SystemClock : IClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}

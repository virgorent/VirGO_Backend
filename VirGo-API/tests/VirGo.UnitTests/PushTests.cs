using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using VirGo.Application.Abstractions;
using VirGo.Application.Jobs;
using VirGo.Application.Push;
using VirGo.Infrastructure.Jobs;
using VirGo.Infrastructure.Push;
using Xunit;

namespace VirGo.UnitTests;

// Spec 105: cliente de FCM sin red (respuestas simuladas) y reglas de entrega.
public sealed class PushTests : IDisposable
{
    private readonly RSA key = RSA.Create(2048);
    private readonly FixedClock clock = new(new DateTime(2026, 12, 7, 18, 0, 0, DateTimeKind.Utc));

    public void Dispose() => key.Dispose();

    [Fact]
    public async Task SendsFcmV1MessageWithChannelAndGenericText()
    {
        var handler = new FakeFcm(HttpStatusCode.OK, "{}");
        using var sender = Sender(handler);

        var result = await sender.SendAsync("token-1", PushMessages.QuoteAnswered("q-1"));

        Assert.Equal(PushResult.Sent, result);
        var send = Assert.Single(handler.Requests, request => request.Uri.Host == "fcm.googleapis.com");
        Assert.Equal("/v1/projects/virgo-test/messages:send", send.Uri.AbsolutePath);
        Assert.Equal("Bearer access-1", send.Authorization);
        using var body = JsonDocument.Parse(send.Body);
        var message = body.RootElement.GetProperty("message");
        Assert.Equal("token-1", message.GetProperty("token").GetString());
        Assert.Equal("Cotización respondida", message.GetProperty("notification").GetProperty("title").GetString());
        Assert.Equal("quote", message.GetProperty("data").GetProperty("type").GetString());
        Assert.Equal("q-1", message.GetProperty("data").GetProperty("id").GetString());
        Assert.Equal("virgo_avisos", message.GetProperty("android").GetProperty("notification").GetProperty("channel_id").GetString());
    }

    [Fact]
    public async Task AccessTokenIsReusedUntilItIsAboutToExpire()
    {
        var handler = new FakeFcm(HttpStatusCode.OK, "{}");
        using var sender = Sender(handler);

        await sender.SendAsync("a", PushMessages.BookingCreated("b-1"));
        await sender.SendAsync("b", PushMessages.BookingCreated("b-1"));
        Assert.Equal(1, handler.TokenRequests);

        clock.Advance(TimeSpan.FromMinutes(55));
        await sender.SendAsync("c", PushMessages.BookingCreated("b-1"));
        Assert.Equal(2, handler.TokenRequests);
    }

    [Fact]
    public void AssertionIsSignedWithTheServiceAccountKey()
    {
        var assertion = FcmPushSender.SignedAssertion(Account(), clock.UtcNow);
        var parts = assertion.Split('.');

        var payload = JsonDocument.Parse(FromBase64Url(parts[1])).RootElement;
        Assert.Equal("push@virgo-test.iam.gserviceaccount.com", payload.GetProperty("iss").GetString());
        Assert.Equal("https://www.googleapis.com/auth/firebase.messaging", payload.GetProperty("scope").GetString());
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"), FromBase64Url(parts[2]), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, """{"error":{"status":"NOT_FOUND","details":[{"errorCode":"UNREGISTERED"}]}}""")]
    [InlineData(HttpStatusCode.BadRequest, """{"error":{"status":"INVALID_ARGUMENT"}}""")]
    public async Task RejectedTokensAreRemoved(HttpStatusCode status, string body)
    {
        var devices = new InMemoryDeviceRepository();
        await devices.RegisterAsync("u1", "dead-token", "android", null, clock.UtcNow, 10);
        using var sender = Sender(new FakeFcm(status, body));
        var dispatcher = new PushDispatcher(devices, sender, NullLogger<PushDispatcher>.Instance);

        var delivery = await dispatcher.SendToUserAsync("u1", PushMessages.MessageCreated("c-1"));

        Assert.Equal(1, delivery.Removed);
        Assert.Empty(await devices.ListForUserAsync("u1"));
    }

    [Fact]
    public async Task TemporaryFailuresAreRetriedByTheQueue()
    {
        var devices = new InMemoryDeviceRepository();
        await devices.RegisterAsync("u1", "token", "android", null, clock.UtcNow, 10);
        using var sender = Sender(new FakeFcm(HttpStatusCode.ServiceUnavailable, "{}"));
        var handler = new PushSendHandler(new PushDispatcher(devices, sender, NullLogger<PushDispatcher>.Instance));

        await Assert.ThrowsAsync<PushDeliveryException>(() => handler.HandleAsync(PushJobs.Create("u1", PushMessages.MessageCreated("c-1"))));
        Assert.Single(await devices.ListForUserAsync("u1"));
    }

    [Fact]
    public async Task WithoutServiceAccountNothingIsSentAndNothingFails()
    {
        Assert.Null(FirebaseServiceAccount.TryParse(null));
        Assert.Null(FirebaseServiceAccount.TryParse("""{"project_id":"x"}"""));
        var devices = new InMemoryDeviceRepository();
        await devices.RegisterAsync("u1", "token", "android", null, clock.UtcNow, 10);
        var handler = new PushSendHandler(new PushDispatcher(devices, new DisabledPushSender(NullLogger<DisabledPushSender>.Instance), NullLogger<PushDispatcher>.Instance));

        await handler.HandleAsync(PushJobs.Create("u1", PushMessages.MessageCreated("c-1")));
    }

    [Fact]
    public async Task BookingPushGoesOnceToClientAndOwner()
    {
        var devices = new InMemoryDeviceRepository();
        await devices.RegisterAsync("client", "t-client", "android", null, clock.UtcNow, 10);
        await devices.RegisterAsync("owner", "t-owner", "android", null, clock.UtcNow, 10);
        var sender = new CountingSender();
        var handler = new BookingCreatedHandler(new InMemoryNoticeRepository(), new PushDispatcher(devices, sender, NullLogger<PushDispatcher>.Instance), clock);

        await handler.HandleAsync(new JobMessage(JobTypes.BookingCreated, new Dictionary<string, string>
        {
            ["bookingId"] = "b-1", ["clientId"] = "client", ["ownerId"] = "owner", ["folio"] = "VG-1", ["date"] = "2027-01-01"
        }));

        Assert.Equal(["t-client", "t-owner"], sender.Tokens.Order(StringComparer.Ordinal).ToArray());
        Assert.All(sender.Messages, message => Assert.Equal("booking", message.Type));
    }

    [Fact]
    public async Task QuoteHandlersCreateNoticeAndPushForTheRecipient()
    {
        var devices = new InMemoryDeviceRepository();
        await devices.RegisterAsync("owner", "t-owner", "android", null, clock.UtcNow, 10);
        var notices = new InMemoryNoticeRepository();
        var sender = new CountingSender();
        var handler = new QuoteCreatedHandler(notices, new PushDispatcher(devices, sender, NullLogger<PushDispatcher>.Instance), clock);
        var job = new JobMessage(JobTypes.QuoteCreated, new Dictionary<string, string> { ["quoteId"] = "q-1", ["ownerId"] = "owner" });

        await handler.HandleAsync(job);
        await handler.HandleAsync(job);

        var notice = Assert.Single(notices.Notices);
        Assert.Equal("owner", notice.UserId);
        Assert.Equal("/quotes/q-1", notice.Link);
        Assert.Equal(["t-owner", "t-owner"], sender.Tokens);
    }

    [Theory]
    [InlineData("confirmed", "booking", "Reserva confirmada")]
    [InlineData("cancelled", "cancellation", "Reserva cancelada")]
    public async Task BookingStatusChangesNotifyTheClient(string status, string kind, string title)
    {
        var devices = new InMemoryDeviceRepository();
        await devices.RegisterAsync("client", "t-client", "android", null, clock.UtcNow, 10);
        var notices = new InMemoryNoticeRepository();
        var sender = new CountingSender();
        var dispatcher = new PushDispatcher(devices, sender, NullLogger<PushDispatcher>.Instance);
        IJobHandler handler = status == "confirmed"
            ? new BookingConfirmedHandler(notices, dispatcher, clock)
            : new BookingCancelledHandler(notices, dispatcher, clock);
        var job = new JobMessage(handler.Type, new Dictionary<string, string> { ["bookingId"] = "b-9", ["clientId"] = "client" });

        await handler.HandleAsync(job);
        await handler.HandleAsync(job);

        var notice = Assert.Single(notices.Notices);
        Assert.Equal(kind, notice.Kind);
        Assert.Equal("/bookings/b-9", notice.Link);
        var push = Assert.Single(sender.Messages.Distinct());
        Assert.Equal(title, push.Title);
        Assert.Equal("booking", push.Type);
        Assert.Equal("b-9", push.Id);
    }

    private FcmPushSender Sender(FakeFcm handler) =>
        new(new HttpClient(handler), Account(), clock, NullLogger<FcmPushSender>.Instance);

    private FirebaseServiceAccount Account() =>
        new("virgo-test", "push@virgo-test.iam.gserviceaccount.com", key.ExportPkcs8PrivateKeyPem(), new Uri("https://oauth2.example.test/token"));

    private static byte[] FromBase64Url(string value)
    {
        var padded = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded.PadRight(padded.Length + ((4 - (padded.Length % 4)) % 4), '='));
    }

    private sealed record SeenRequest(Uri Uri, string? Authorization, string Body);

    private sealed class FakeFcm(HttpStatusCode sendStatus, string sendBody) : HttpMessageHandler
    {
        public List<SeenRequest> Requests { get; } = [];

        public int TokenRequests { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new SeenRequest(request.RequestUri!, request.Headers.Authorization?.ToString(), body));
            if (request.RequestUri!.Host == "oauth2.example.test")
            {
                TokenRequests++;
                return Json(HttpStatusCode.OK, $$"""{"access_token":"access-{{TokenRequests}}","expires_in":3600}""");
            }

            return Json(sendStatus, sendBody);
        }

        private static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private sealed class CountingSender : IPushSender
    {
        public List<string> Tokens { get; } = [];

        public List<PushMessage> Messages { get; } = [];

        public Task<PushResult> SendAsync(string token, PushMessage message, CancellationToken cancellationToken = default)
        {
            Tokens.Add(token);
            Messages.Add(message);
            return Task.FromResult(PushResult.Sent);
        }
    }

    private sealed class FixedClock(DateTime now) : IClock
    {
        private DateTime current = now;

        public DateTime UtcNow => current;

        public void Advance(TimeSpan delta) => current = current.Add(delta);
    }
}

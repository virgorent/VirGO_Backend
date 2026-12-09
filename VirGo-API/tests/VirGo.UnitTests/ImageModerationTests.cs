using Amazon.Rekognition;
using Amazon.Rekognition.Model;
using Microsoft.Extensions.Logging.Abstractions;
using VirGo.Application.Abstractions;
using VirGo.Application.Media;
using VirGo.Infrastructure.Media;
using Xunit;
using AppLabel = VirGo.Application.Media.ModerationLabel;
using AwsLabel = Amazon.Rekognition.Model.ModerationLabel;

namespace VirGo.UnitTests;

// Spec 907: moderación de fotos con Amazon Rekognition antes de publicarlas.
public sealed class ImageModerationTests
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];

    [Theory]
    [InlineData("Explicit", "")]
    [InlineData("Exposed Female Nipple", "Explicit Nudity")]
    [InlineData("Violence", "")]
    [InlineData("Visually Disturbing", "")]
    [InlineData("Hate Symbols", "")]
    [InlineData("Rude Gestures", "")]
    [InlineData("Obstructed Intimate Parts", "Non-Explicit Nudity of Intimate parts and Kissing")]
    [InlineData("Partially Exposed Female Breast", "Non-Explicit Nudity")]
    [InlineData("Implied Nudity", "Non-Explicit Nudity")]
    public void BlocksProhibitedCategories(string name, string parent)
    {
        var result = ModerationPolicy.Evaluate([new AppLabel(name, parent, 92f)]);

        Assert.Equal(ModerationVerdict.Blocked, result.Verdict);
    }

    [Theory]
    [InlineData("Swimwear or Underwear", "")]
    [InlineData("Alcohol", "")]
    [InlineData("Drugs & Tobacco", "")]
    [InlineData("Gambling", "")]
    [InlineData("Kissing on the Lips", "Non-Explicit Nudity of Intimate parts and Kissing")]
    [InlineData("Bare Back", "Non-Explicit Nudity")]
    [InlineData("Exposed Male Nipple", "Non-Explicit Nudity")]
    public void AllowsNormalEventPhotos(string name, string parent)
    {
        var result = ModerationPolicy.Evaluate([new AppLabel(name, parent, 99f)]);

        Assert.Equal(ModerationVerdict.Allowed, result.Verdict);
    }

    [Fact]
    public void IgnoresLabelsBelowTheConfidenceThreshold()
    {
        Assert.Equal(ModerationVerdict.Allowed, ModerationPolicy.Evaluate([new AppLabel("Explicit", "", 69.9f)]).Verdict);
        Assert.Equal(ModerationVerdict.Blocked, ModerationPolicy.Evaluate([new AppLabel("Explicit", "", 70f)]).Verdict);
        Assert.Equal(ModerationVerdict.Allowed, ModerationPolicy.Evaluate([]).Verdict);
    }

    [Fact]
    public void BuildsARequestThatReadsTheObjectFromS3()
    {
        var request = RekognitionImageModerator.BuildRequest("virgo-media-1", "pending/venues/abc/photo.jpg");

        Assert.Equal("virgo-media-1", request.Image.S3Object.Bucket);
        Assert.Equal("pending/venues/abc/photo.jpg", request.Image.S3Object.Name);
        Assert.Null(request.Image.Bytes);
        Assert.Equal(ModerationPolicy.MinConfidence, request.MinConfidence);
    }

    [Fact]
    public async Task RekognitionLabelsAreMappedToADecision()
    {
        using var client = new FakeRekognition(_ => new DetectModerationLabelsResponse
        {
            ModerationLabels = [new AwsLabel { Name = "Violence", ParentName = "", Confidence = 88f }]
        });
        var moderator = new RekognitionImageModerator(client, "bucket", NullLogger<RekognitionImageModerator>.Instance);

        var result = await moderator.CheckAsync("pending/venues/abc/photo.jpg");

        Assert.Equal(ModerationVerdict.Blocked, result.Verdict);
        Assert.Equal("Violence", result.Category);
    }

    [Fact]
    public async Task ServiceErrorsFailClosed()
    {
        using var client = new FakeRekognition(_ => throw new AmazonRekognitionException("Throttled") { ErrorCode = "ThrottlingException" });
        var moderator = new RekognitionImageModerator(client, "bucket", NullLogger<RekognitionImageModerator>.Instance);

        Assert.Equal(ModerationVerdict.Unavailable, (await moderator.CheckAsync("pending/x.jpg")).Verdict);
    }

    [Fact]
    public async Task NetworkErrorsFailClosed()
    {
        using var client = new FakeRekognition(_ => throw new HttpRequestException("down"));
        var moderator = new RekognitionImageModerator(client, "bucket", NullLogger<RekognitionImageModerator>.Instance);

        Assert.Equal(ModerationVerdict.Unavailable, (await moderator.CheckAsync("pending/x.jpg")).Verdict);
    }

    [Fact]
    public async Task ConfirmDeletesBlockedPhotosWithoutNamingTheCategory()
    {
        var storage = new InMemoryMediaStorage();
        var moderator = new InMemoryImageModerator();
        var handler = new UploadHandler(storage, new FixedClock(), moderator);
        var ticket = (await handler.CreateAsync("u1", "venue_photo", "image/jpeg", 10)).Value!;
        storage.Put(ticket.Key, JpegBytes);
        moderator.Block(ticket.Key, "Explicit");

        var outcome = await handler.ConfirmAsync("u1", ticket.Key);

        Assert.Equal(UploadOutcomeKind.Invalid, outcome.Kind);
        Assert.Equal([UploadHandler.BlockedMessage], outcome.Errors!["file"]);
        Assert.DoesNotContain("Explicit", outcome.Errors["file"][0], StringComparison.Ordinal);
        Assert.False(storage.Contains(ticket.Key));
        Assert.False(storage.Contains(UploadHandler.FinalKey(ticket.Key)));
    }

    [Fact]
    public async Task ConfirmDoesNotPublishWhenModerationIsUnavailable()
    {
        var storage = new InMemoryMediaStorage();
        var moderator = new InMemoryImageModerator();
        var handler = new UploadHandler(storage, new FixedClock(), moderator);
        var ticket = (await handler.CreateAsync("u1", "venue_photo", "image/jpeg", 10)).Value!;
        storage.Put(ticket.Key, JpegBytes);
        moderator.FailOn(ticket.Key);

        var outcome = await handler.ConfirmAsync("u1", ticket.Key);

        Assert.Equal(UploadOutcomeKind.ModerationUnavailable, outcome.Kind);
        Assert.True(storage.Contains(ticket.Key));
        Assert.False(storage.Contains(UploadHandler.FinalKey(ticket.Key)));
    }

    private sealed class FakeRekognition(Func<DetectModerationLabelsRequest, DetectModerationLabelsResponse> respond)
        : AmazonRekognitionClient(new Amazon.Runtime.BasicAWSCredentials("AKIAEXAMPLE", "example-secret"), Amazon.RegionEndpoint.USEast1)
    {
        public override Task<DetectModerationLabelsResponse> DetectModerationLabelsAsync(DetectModerationLabelsRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(respond(request));
    }

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
    }
}

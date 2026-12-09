using VirGo.Application.Abstractions;
using VirGo.Application.Media;
using VirGo.Infrastructure.Media;
using Xunit;

namespace VirGo.UnitTests;

// Spec 904: subida de fotos con URL prefirmada y revisión de bytes reales.
public sealed class UploadTests
{
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];

    [Fact]
    public void DetectsJpegAndPngByTheirBytes()
    {
        Assert.Equal("image/jpeg", ImageSignature.Detect(JpegBytes));
        Assert.Equal("image/png", ImageSignature.Detect(PngBytes));
    }

    [Theory]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38 })] // GIF
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46 })] // PDF
    [InlineData(new byte[] { 0x3C, 0x73, 0x76, 0x67 })] // <svg
    [InlineData(new byte[] { 0xFF, 0xD8 })]
    [InlineData(new byte[] { })]
    public void RejectsOtherFormats(byte[] head) => Assert.Null(ImageSignature.Detect(head));

    [Fact]
    public async Task CreateBuildsAKeyWithoutTheUserId()
    {
        var handler = new UploadHandler(new InMemoryMediaStorage(), new FixedClock(), new InMemoryImageModerator());

        var outcome = await handler.CreateAsync("8f6b8b48-f5d0-4f65-8fb0-2a7f0f6ab4b1", "venue_photo", "image/png", 1000);

        Assert.Equal(UploadOutcomeKind.Ok, outcome.Kind);
        Assert.StartsWith("pending/venues/", outcome.Value!.Key, StringComparison.Ordinal);
        Assert.EndsWith(".png", outcome.Value.Key, StringComparison.Ordinal);
        Assert.DoesNotContain("8f6b8b48", outcome.Value.Key, StringComparison.Ordinal);
        Assert.Equal(new DateTime(2026, 12, 3, 12, 5, 0, DateTimeKind.Utc), outcome.Value.ExpiresAt);
    }

    [Theory]
    [InlineData("avatar", "image/png", 10L, "purpose")]
    [InlineData("venue_photo", "image/gif", 10L, "contentType")]
    [InlineData("venue_photo", "image/png", 0L, "size")]
    [InlineData("venue_photo", "image/png", 5242881L, "size")]
    public async Task CreateRejectsInvalidRequestsByField(string purpose, string contentType, long size, string field)
    {
        var outcome = await new UploadHandler(new InMemoryMediaStorage(), new FixedClock(), new InMemoryImageModerator()).CreateAsync("u1", purpose, contentType, size);

        Assert.Equal(UploadOutcomeKind.Invalid, outcome.Kind);
        Assert.True(outcome.Errors!.ContainsKey(field));
    }

    [Fact]
    public async Task UnconfiguredStorageIsReported()
    {
        var outcome = await new UploadHandler(new UnconfiguredMediaStorage(), new FixedClock(), new InMemoryImageModerator()).CreateAsync("u1", "venue_photo", "image/jpeg", 10);
        Assert.Equal(UploadOutcomeKind.NotConfigured, outcome.Kind);
    }

    [Fact]
    public async Task ConfirmAcceptsARealImageOfTheSameType()
    {
        var storage = new InMemoryMediaStorage();
        var handler = new UploadHandler(storage, new FixedClock(), new InMemoryImageModerator());
        var ticket = (await handler.CreateAsync("u1", "provider_photo", "image/jpeg", 10)).Value!;
        storage.Put(ticket.Key, JpegBytes);

        var outcome = await handler.ConfirmAsync("u1", ticket.Key);

        Assert.Equal(UploadOutcomeKind.Ok, outcome.Kind);
        Assert.Equal(ticket.Url, outcome.Value);
    }

    [Fact]
    public async Task ConfirmDeletesFilesThatAreNotWhatTheySay()
    {
        var storage = new InMemoryMediaStorage();
        var handler = new UploadHandler(storage, new FixedClock(), new InMemoryImageModerator());
        var ticket = (await handler.CreateAsync("u1", "venue_photo", "image/jpeg", 10)).Value!;
        storage.Put(ticket.Key, PngBytes);

        var outcome = await handler.ConfirmAsync("u1", ticket.Key);

        Assert.Equal(UploadOutcomeKind.Invalid, outcome.Kind);
        Assert.True(outcome.Errors!.ContainsKey("file"));
        Assert.False(storage.Contains(ticket.Key));
    }

    [Fact]
    public async Task ConfirmRejectsKeysOfOtherPeopleAndPathTricks()
    {
        var storage = new InMemoryMediaStorage();
        var handler = new UploadHandler(storage, new FixedClock(), new InMemoryImageModerator());
        var ticket = (await handler.CreateAsync("u1", "venue_photo", "image/jpeg", 10)).Value!;
        storage.Put(ticket.Key, JpegBytes);

        Assert.Equal(UploadOutcomeKind.Invalid, (await handler.ConfirmAsync("u2", ticket.Key)).Kind);
        Assert.Equal(UploadOutcomeKind.Invalid, (await handler.ConfirmAsync("u1", "../" + ticket.Key)).Kind);
        Assert.Equal(UploadOutcomeKind.Invalid, (await handler.ConfirmAsync("u1", null)).Kind);
    }

    [Fact]
    public async Task ConfirmReportsMissingFiles()
    {
        var handler = new UploadHandler(new InMemoryMediaStorage(), new FixedClock(), new InMemoryImageModerator());
        var ticket = (await handler.CreateAsync("u1", "floor_plan", "image/png", 10)).Value!;

        Assert.Equal(UploadOutcomeKind.NotFound, (await handler.ConfirmAsync("u1", ticket.Key)).Kind);
    }

    [Fact]
    public async Task PresignedPutSignsTheDeclaredSize()
    {
        // Credenciales de ejemplo: la firma se calcula en local, no hay llamada a AWS.
        using var s3 = new Amazon.S3.AmazonS3Client(new Amazon.Runtime.BasicAWSCredentials("AKIAEXAMPLE", "example-secret"), Amazon.RegionEndpoint.USEast1);

        var url = await s3.GetPreSignedURLAsync(VirGo.Infrastructure.Media.S3MediaStorage.PresignRequest(
            "bucket", "pending/venues/abc/photo.jpg", "image/jpeg", 1234, DateTime.UtcNow.AddMinutes(5)));

        var signedHeaders = Uri.UnescapeDataString(url.Split("X-Amz-SignedHeaders=")[1].Split('&')[0]);
        Assert.Contains("content-length", signedHeaders, StringComparison.Ordinal);
        Assert.Contains("content-type", signedHeaders, StringComparison.Ordinal);
    }

    private sealed class FixedClock : IClock
    {
        public DateTime UtcNow => new(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
    }
}

using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace VirGo.IntegrationTests;

/// <summary>Spec 102: compresión de respuestas con exclusión de /api/v1/auth (BREACH).</summary>
public sealed class CompressionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task CatalogIsGzippedWhenAsked()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/venues");
        request.Headers.Add("Accept-Encoding", "gzip");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["gzip"], response.Content.Headers.ContentEncoding);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        await using var body = new GZipStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
        using var json = await JsonDocument.ParseAsync(body);
        Assert.Equal(JsonValueKind.Array, json.RootElement.GetProperty("data").ValueKind);
    }

    [Fact]
    public async Task BrotliIsPreferred()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/venues");
        request.Headers.Add("Accept-Encoding", "br, gzip");

        using var response = await client.SendAsync(request);

        Assert.Equal(["br"], response.Content.Headers.ContentEncoding);
        await using var body = new BrotliStream(await response.Content.ReadAsStreamAsync(), CompressionMode.Decompress);
        using var json = await JsonDocument.ParseAsync(body);
        Assert.True(json.RootElement.TryGetProperty("data", out _));
    }

    [Fact]
    public async Task NoAcceptEncodingMeansNoCompression()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/venues");

        Assert.Empty(response.Content.Headers.ContentEncoding);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.TryGetProperty("data", out _));
    }

    [Theory]
    [InlineData("/api/v1/auth/login")]
    [InlineData("/api/v1/auth/register")]
    [InlineData("/API/V1/AUTH/login")]
    public async Task AuthResponsesAreNeverCompressed(string path)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { email = "nadie@example.invalid", password = "incorrecta-123" })
        };
        request.Headers.Add("Accept-Encoding", "br, gzip");

        using var response = await client.SendAsync(request);

        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task ProblemDetailsAreCompressed()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/venues/{Guid.NewGuid()}");
        request.Headers.Add("Accept-Encoding", "gzip");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(["gzip"], response.Content.Headers.ContentEncoding);
    }
}

using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using VirGo.Application.Marketplace;
using Xunit;

namespace VirGo.IntegrationTests;

/// <summary>Spec 111: salones cercanos a la ubicación del usuario en <c>GET /api/v1/venues</c>.</summary>
public sealed class NearbyVenuesTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Punto lejos del salón de ejemplo del Centro, para que no interfiera.
    private const double Latitude = 21.5;
    private const double Longitude = -100.0;
    private const string OwnerId = "44444444-4444-4444-8444-444444444444";

    [Fact]
    public async Task ReturnsVenuesInsideTheRadiusNearestFirst()
    {
        var oneKm = await CreateVenueAsync("Salón a 1 km", Latitude + 0.009, publish: true);
        var nineKm = await CreateVenueAsync("Salón a 9 km", Latitude + 0.081, publish: true);
        await CreateVenueAsync("Salón a 14 km", Latitude + 0.126, publish: true);

        using var json = await GetAsync($"/api/v1/venues?lat={Number(Latitude)}&lng={Number(Longitude)}&radiusKm=10");

        var items = json.RootElement.GetProperty("data").EnumerateArray().ToList();
        Assert.Equal([oneKm, nineKm], items.Select(item => item.GetProperty("id").GetString()));
        Assert.Equal(1.0, items[0].GetProperty("distanceKm").GetDouble(), 1);
        Assert.Equal(9.0, items[1].GetProperty("distanceKm").GetDouble(), 1);
        Assert.Equal("Point", items[0].GetProperty("location").GetProperty("type").GetString());
    }

    [Fact]
    public async Task EmptyRadiusIsAnEmptyList()
    {
        using var json = await GetAsync("/api/v1/venues?lat=-45&lng=170&radiusKm=1");

        Assert.Empty(json.RootElement.GetProperty("data").EnumerateArray());
        Assert.False(json.RootElement.GetProperty("page").GetProperty("hasMore").GetBoolean());
    }

    [Theory]
    [InlineData("lat=91&lng=-100", "lat")]
    [InlineData("lat=20&lng=-181", "lng")]
    [InlineData("lng=-100", "lat")]
    [InlineData("lat=20", "lng")]
    [InlineData("lat=20&lng=-100&radiusKm=0", "radiusKm")]
    [InlineData("lat=20&lng=-100&radiusKm=51", "radiusKm")]
    [InlineData("radiusKm=5", "radiusKm")]
    public async Task InvalidLocationParametersAreFieldErrors(string query, string field)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/v1/venues?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty(field, out _), query);
    }

    [Fact]
    public async Task ListAndDetailIncludeTheLocation()
    {
        var id = await CreateVenueAsync("Salón con punto", Latitude - 0.2, publish: true);

        using var list = await GetAsync("/api/v1/venues");
        var item = list.RootElement.GetProperty("data").EnumerateArray().Single(venue => venue.GetProperty("id").GetString() == id);
        var coordinates = item.GetProperty("location").GetProperty("coordinates").EnumerateArray().Select(value => value.GetDouble()).ToArray();
        Assert.Equal([Longitude, Latitude - 0.2], coordinates);
        Assert.False(item.TryGetProperty("distanceKm", out _));

        using var detail = await GetAsync($"/api/v1/venues/{id}");
        Assert.Equal("Point", detail.RootElement.GetProperty("location").GetProperty("type").GetString());
    }

    [Fact]
    public async Task DraftsNeverAppearNearby()
    {
        var draft = await CreateVenueAsync("Borrador cercano", Latitude - 0.4005, publish: false);

        using var json = await GetAsync($"/api/v1/venues?lat={Number(Latitude - 0.4)}&lng={Number(Longitude)}&radiusKm=1");

        Assert.DoesNotContain(json.RootElement.GetProperty("data").EnumerateArray(), item => item.GetProperty("id").GetString() == draft);
    }

    private async Task<JsonDocument> GetAsync(string path)
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private async Task<string> CreateVenueAsync(string name, double latitude, bool publish)
    {
        using var scope = factory.Services.CreateScope();
        var venues = scope.ServiceProvider.GetRequiredService<IVenueRepository>();
        var venue = await venues.CreateAsync(new CreateVenueCommand(
            OwnerId, name, name[..Math.Min(name.Length, 20)], "Salón de prueba de cercanía.", "Querétaro", "Centro",
            [Longitude, latitude], 150, 30000m, "day", 4, [], [new VenuePhotoCommand("https://example.com/foto.jpg", 0)], ["Salon"], []));
        if (publish)
        {
            Assert.NotNull(await venues.PublishAsync(venue.Id, OwnerId));
        }

        return venue.Id;
    }

    private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);
}

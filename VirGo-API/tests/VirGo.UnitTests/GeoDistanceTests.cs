using VirGo.Application.Marketplace;

namespace VirGo.UnitTests;

/// <summary>Spec 111: distancia de Haversine usada por el repositorio en memoria.</summary>
public sealed class GeoDistanceTests
{
    [Fact]
    public void SamePointIsZero()
    {
        var query = new GeoQuery(20.5888, -100.3899, 10);

        Assert.Equal(0, query.DistanceKmTo([-100.3899, 20.5888]), 6);
    }

    [Fact]
    public void OneDegreeOfLongitudeAtTheEquatorIsAbout111Km()
    {
        var query = new GeoQuery(0, 0, 50);

        Assert.Equal(111.195, query.DistanceKmTo([1, 0]), 2);
    }

    [Fact]
    public void CoordinatesUseGeoJsonOrderLongitudeFirst()
    {
        var query = new GeoQuery(0, 0, 50);

        // [lng, lat] = [0, 1]: un grado hacia el norte, la misma distancia que uno hacia el este.
        Assert.Equal(query.DistanceKmTo([1, 0]), query.DistanceKmTo([0, 1]), 6);
    }

    [Fact]
    public void QueretaroCentroToJuriquillaIsAbout14Km()
    {
        var centro = new GeoQuery(20.5888, -100.3899, 50);

        Assert.InRange(centro.DistanceKmTo([-100.4447, 20.7046]), 13.5, 14.5);
    }
}

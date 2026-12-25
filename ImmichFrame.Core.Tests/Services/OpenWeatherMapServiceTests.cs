using ImmichFrame.Core.Interfaces;
using Moq;
using NUnit.Framework;
using OpenWeatherMap;
using OpenWeatherMap.Models;
using UnitsNet;

namespace ImmichFrame.Core.Tests.Services;

[TestFixture]
public class OpenWeatherMapServiceTests
{
    private Mock<IGeneralSettings> _settings = null!;
    private Mock<IOpenWeatherMapService> _owm = null!;
    private OpenWeatherMapOptions? _lastOptions;
    private int _factoryCalls;

    [SetUp]
    public void Setup()
    {
        _settings = new Mock<IGeneralSettings>();
        _settings.SetupGet(s => s.WeatherApiKey).Returns("test-api-key");
        _settings.SetupGet(s => s.UnitSystem).Returns("metric");
        _settings.SetupGet(s => s.Language).Returns("en");
        _settings.SetupGet(s => s.WeatherLatLong).Returns("40.7128,-74.0060");

        _owm = new Mock<IOpenWeatherMapService>();
        _lastOptions = null;
        _factoryCalls = 0;
    }

    private OpenWeatherMapService CreateService(int maxCacheSize = OpenWeatherMapService.DefaultMaxCacheSize) =>
        new(_settings.Object, options =>
        {
            _factoryCalls++;
            _lastOptions = options;
            return _owm.Object;
        }, maxCacheSize);

    private static WeatherInfo MakeWeatherInfo(string city, double tempCelsius, string description, string iconId) =>
        new()
        {
            CityName = city,
            Main = new() { Temperature = Temperature.FromDegreesCelsius(tempCelsius) },
            Weather = [new() { Description = description, IconId = iconId }]
        };

    [TestCase(-90.01, 0)]
    [TestCase(90.01, 0)]
    [TestCase(0, -180.01)]
    [TestCase(0, 180.01)]
    [TestCase(double.NaN, 0)]
    [TestCase(0, double.NaN)]
    [TestCase(double.PositiveInfinity, 0)]
    [TestCase(0, double.NegativeInfinity)]
    public async Task GetWeather_InvalidCoordinates_ReturnsNullWithoutCallingApi(double lat, double lon)
    {
        using var service = CreateService();

        var result = await service.GetWeather(lat, lon);

        Assert.That(result, Is.Null);
        Assert.That(_factoryCalls, Is.EqualTo(0));
    }

    [TestCase(0, 0)]
    [TestCase(-90, -180)]
    [TestCase(90, 180)]
    public async Task GetWeather_BoundaryValidCoordinates_CallsApi(double lat, double lon)
    {
        _owm.Setup(x => x.GetCurrentWeatherAsync(lat, lon))
            .ReturnsAsync(MakeWeatherInfo("Boundary", 20, "clear", "01d"));

        using var service = CreateService();

        var result = await service.GetWeather(lat, lon);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Location, Is.EqualTo("Boundary"));
        Assert.That(_factoryCalls, Is.EqualTo(1));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task GetWeather_MissingApiKey_ReturnsNullWithoutCallingApi(string? apiKey)
    {
        _settings.SetupGet(s => s.WeatherApiKey).Returns(apiKey);
        using var service = CreateService();

        var result = await service.GetWeather(48.8566, 2.3522);

        Assert.That(result, Is.Null);
        Assert.That(_factoryCalls, Is.EqualTo(0));
    }

    [Test]
    public async Task GetWeather_ApiThrows_ReturnsNullAndDoesNotCacheFailure()
    {
        _owm.SetupSequence(x => x.GetCurrentWeatherAsync(48.85, 2.35))
            .ThrowsAsync(new HttpRequestException("rate limited"))
            .ReturnsAsync(MakeWeatherInfo("Paris", 18, "cloudy", "03d"));

        using var service = CreateService();

        var failed = await service.GetWeather(48.8566, 2.3522);
        var recovered = await service.GetWeather(48.8566, 2.3522);

        Assert.That(failed, Is.Null);
        Assert.That(recovered, Is.Not.Null);
        Assert.That(recovered!.Location, Is.EqualTo("Paris"));
        Assert.That(_factoryCalls, Is.EqualTo(2));
    }

    [Test]
    public async Task GetWeather_CachesByRoundedCoordinates_AndIsolatesDifferentLocations()
    {
        _owm.Setup(x => x.GetCurrentWeatherAsync(48.85, 2.35))
            .ReturnsAsync(MakeWeatherInfo("Paris", 18.5, "light rain", "10d"));
        _owm.Setup(x => x.GetCurrentWeatherAsync(35.70, 139.65))
            .ReturnsAsync(MakeWeatherInfo("Tokyo", 24.0, "clear sky", "01d"));

        using var service = CreateService();

        var paris1 = await service.GetWeather(48.8561, 2.3521);
        var paris2 = await service.GetWeather(48.8569, 2.3524); // rounds to same 48.86, 2.35
        var tokyo1 = await service.GetWeather(35.6762, 139.6503);
        var tokyo2 = await service.GetWeather(35.6764, 139.6501);

        Assert.Multiple(() =>
        {
            Assert.That(paris1!.Location, Is.EqualTo("Paris"));
            Assert.That(paris2!.Location, Is.EqualTo("Paris"));
            Assert.That(tokyo1!.Location, Is.EqualTo("Tokyo"));
            Assert.That(tokyo2!.Location, Is.EqualTo("Tokyo"));
            Assert.That(_factoryCalls, Is.EqualTo(2));
            Assert.That(_lastOptions?.ApiKey, Is.EqualTo("test-api-key"));
            Assert.That(_lastOptions?.UnitSystem, Is.EqualTo("metric"));
            Assert.That(_lastOptions?.Language, Is.EqualTo("en"));
        });
    }

    [Test]
    public async Task GetWeather_RespectsBoundedCacheSize()
    {
        _owm.Setup(x => x.GetCurrentWeatherAsync(It.IsAny<double>(), It.IsAny<double>()))
            .ReturnsAsync((double lat, double _) =>
                MakeWeatherInfo($"City-{lat:F2}", 15, "clear", "01d"));

        using var service = CreateService(maxCacheSize: 2);

        await service.GetWeather(1.00, 1.00);
        await service.GetWeather(2.00, 2.00);
        await service.GetWeather(3.00, 3.00); // forces eviction when cache size limit (2) is exceeded
        await service.GetWeather(4.00, 4.00);

        Assert.That(_factoryCalls, Is.EqualTo(4));
    }
}

using System.Net;
using ImmichFrame.Core.Interfaces;
using ImmichFrame.Core.Models;
using ImmichFrame.WebApi.Models;
using ImmichFrame.WebApi.Tests.Mocks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace ImmichFrame.WebApi.Tests.Controllers;

[TestFixture]
public class WeatherControllerTests
{
    private WebApplicationFactory<Program> _factory = null!;
    private Mock<IWeatherService> _weatherService = null!;
    private GeneralSettings _generalSettings = null!;

    [SetUp]
    public void Setup()
    {
        _weatherService = new Mock<IWeatherService>();
        _generalSettings = new GeneralSettings
        {
            WeatherApiKey = "super-secret-weather-key",
            AuthenticationSecret = "my-auth-secret"
        };

        var serverSettings = new ServerSettings
        {
            GeneralSettingsImpl = _generalSettings,
            AccountsImpl = new List<ServerAccountSettings>
            {
                new()
                {
                    ImmichServerUrl = "http://mock-immich-server.com",
                    ApiKey = "secret-api-key",
                }
            }
        };

        var versionHandler = new Mock<HttpMessageHandler>().WithServerVersion();

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.UseMockHandler(versionHandler);
                    services.AddSingleton<ISettingsProvider>(new StaticSettingsProvider(serverSettings));
                    services.AddSingleton<IServerSettings>(serverSettings);
                    services.AddSingleton<IGeneralSettings>(_generalSettings);
                    services.AddSingleton(_weatherService.Object);
                });
            });
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
    }

    [Test]
    public async Task GetWeatherAtLocation_WithoutAuth_ReturnsUnauthorized()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/Weather/location?lat=48.86&lon=2.35");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [TestCase(91, 0)]
    [TestCase(-91, 0)]
    [TestCase(0, 181)]
    [TestCase(0, -181)]
    public async Task GetWeatherAtLocation_InvalidCoordinates_ReturnsBadRequest(double lat, double lon)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "my-auth-secret");

        var response = await client.GetAsync($"/api/Weather/location?lat={lat}&lon={lon}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        _weatherService.Verify(s => s.GetWeather(It.IsAny<double>(), It.IsAny<double>()), Times.Never);
    }

    [Test]
    public async Task GetWeatherAtLocation_ValidCoordinates_ReturnsWeatherWithoutApiKey()
    {
        _weatherService.Setup(s => s.GetWeather(48.85, 2.35))
            .ReturnsAsync(new Weather
            {
                Location = "Paris",
                Temperature = 20.5,
                Unit = "°C",
                TemperatureUnit = "20.5 °C",
                Description = "clear sky",
                IconId = "01d"
            });

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "my-auth-secret");

        var response = await client.GetAsync("/api/Weather/location?lat=48.86&lon=2.35");

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(body, Does.Contain("Paris"));
            Assert.That(body, Does.Contain("20.5"));
            Assert.That(body, Does.Not.Contain("super-secret-weather-key"));
        });
    }

    [Test]
    public async Task GetWeatherAtLocation_WhenServiceReturnsNull_ReturnsNoContent()
    {
        _weatherService.Setup(s => s.GetWeather(0, 0)).ReturnsAsync((IWeather?)null);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "my-auth-secret");

        var response = await client.GetAsync("/api/Weather/location?lat=0&lon=0");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }
}

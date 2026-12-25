using System.Globalization;
using ImmichFrame.Core.Helpers;
using ImmichFrame.Core.Interfaces;
using Microsoft.Extensions.Caching.Memory;

public class OpenWeatherMapService : IWeatherService, IDisposable
{
    public const int DefaultMaxCacheSize = 256;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly IGeneralSettings _settings;
    private readonly Func<OpenWeatherMap.OpenWeatherMapOptions, OpenWeatherMap.IOpenWeatherMapService> _serviceFactory;
    private readonly MemoryCache _weatherCache;

    public OpenWeatherMapService(IGeneralSettings settings)
        : this(settings, options => new OpenWeatherMap.OpenWeatherMapService(options), DefaultMaxCacheSize)
    {
    }

    public OpenWeatherMapService(
        IGeneralSettings settings,
        Func<OpenWeatherMap.OpenWeatherMapOptions, OpenWeatherMap.IOpenWeatherMapService> serviceFactory,
        int maxCacheSize = DefaultMaxCacheSize)
    {
        _settings = settings;
        _serviceFactory = serviceFactory;
        _weatherCache = new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = maxCacheSize
        });
    }

    public static bool AreCoordinatesValid(double latitude, double longitude) =>
        double.IsFinite(latitude) && latitude >= -90 && latitude <= 90 &&
        double.IsFinite(longitude) && longitude >= -180 && longitude <= 180;

    public static double RoundCoordinate(double value) =>
        Math.Round(value * 20.0, MidpointRounding.AwayFromZero) / 20.0;

    public async Task<IWeather?> GetWeather()
    {
        var weatherLatLong = _settings.WeatherLatLong;

        var weatherLat = !string.IsNullOrWhiteSpace(weatherLatLong) ? float.Parse(weatherLatLong!.Split(',')[0]) : 0f;
        var weatherLong = !string.IsNullOrWhiteSpace(weatherLatLong) ? float.Parse(weatherLatLong!.Split(',')[1]) : 0f;

        return await GetWeather(weatherLat, weatherLong);
    }

    public async Task<IWeather?> GetWeather(double latitude, double longitude)
    {
        if (string.IsNullOrWhiteSpace(_settings.WeatherApiKey))
        {
            return null;
        }

        if (!AreCoordinatesValid(latitude, longitude))
        {
            return null;
        }

        var roundedLat = RoundCoordinate(latitude);
        var roundedLon = RoundCoordinate(longitude);
        var cacheKey = string.Format(
            CultureInfo.InvariantCulture,
            "weather:{0:F2},{1:F2}:{2}:{3}",
            roundedLat,
            roundedLon,
            _settings.UnitSystem,
            _settings.Language);

        if (_weatherCache.TryGetValue(cacheKey, out IWeather? cachedWeather))
        {
            return cachedWeather;
        }

        OpenWeatherMap.OpenWeatherMapOptions options = new OpenWeatherMap.OpenWeatherMapOptions
        {
            ApiKey = _settings.WeatherApiKey,
            UnitSystem = _settings.UnitSystem,
            Language = _settings.Language,
        };

        try
        {
            var openWeatherMapService = _serviceFactory(options);
            var weatherInfo = await openWeatherMapService.GetCurrentWeatherAsync(roundedLat, roundedLon);
            if (weatherInfo == null)
            {
                return null;
            }

            var weather = weatherInfo.ToWeather();

            _weatherCache.Set(cacheKey, weather, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheDuration,
                Size = 1
            });

            return weather;
        }
        catch
        {
            //do nothing and return null
        }

        return null;
    }

    public void Dispose()
    {
        _weatherCache.Dispose();
    }
}
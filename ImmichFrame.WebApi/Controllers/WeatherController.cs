using ImmichFrame.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ImmichFrame.WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class WeatherController : ControllerBase
    {
        private readonly ILogger<AssetController> _logger;
        private readonly IWeatherService _weatherService;

        public WeatherController(ILogger<AssetController> logger, IWeatherService weatherService)
        {
            _logger = logger;
            _weatherService = weatherService;
        }

        [HttpGet(Name = "GetWeather")]
        public async Task<IWeather?> GetWeather(string clientIdentifier = "")
        {
            var sanitizedClientIdentifier = clientIdentifier.SanitizeString();
            _logger.LogDebug("Weather requested by '{sanitizedClientIdentifier}'", sanitizedClientIdentifier);
            return await _weatherService.GetWeather();
        }

        [HttpGet("location", Name = "GetWeatherAtLocation")]
        public async Task<ActionResult<IWeather?>> GetWeatherAtLocation(double lat, double lon, string clientIdentifier = "")
        {
            if (!OpenWeatherMapService.AreCoordinatesValid(lat, lon))
            {
                return BadRequest("Latitude must be between -90 and 90, and longitude must be between -180 and 180.");
            }

            var roundedLat = OpenWeatherMapService.RoundCoordinate(lat);
            var roundedLon = OpenWeatherMapService.RoundCoordinate(lon);
            var sanitizedClientIdentifier = clientIdentifier.SanitizeString();
            _logger.LogDebug("Location weather requested by '{sanitizedClientIdentifier}' for ({lat:F2}, {lon:F2})", sanitizedClientIdentifier, roundedLat, roundedLon);
            var weather = await _weatherService.GetWeather(roundedLat, roundedLon);
            return weather is null ? NoContent() : Ok(weather);
        }
    }
}

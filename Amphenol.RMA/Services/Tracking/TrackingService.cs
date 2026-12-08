using Amphenol.RMA.Models.Enumerations;
using Amphenol.RMA.Models.Services.Tracking;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Amphenol.RMA.Services.Tracking
{
    public interface ITrackingService
    {
        public Task<TrackingResult> TrackShipmentAsync(string trackingNumber, Carrier carrier, CancellationToken cancellationToken = default);
    }
    public sealed class ShipmentTrackingOptions
    {
        public required string ApiKey { get; init; }
    }
    internal class TrackingService(HttpClient httpClient, IOptions<ShipmentTrackingOptions> options, IMemoryCache cache) : ITrackingService
    {
        public async Task<TrackingResult> TrackShipmentAsync(string trackingNumber, Carrier carrier, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(trackingNumber);

            var normalizedTrackingNumber = trackingNumber.Trim();
            var cacheKey = $"shipment-tracking:{carrier}:{normalizedTrackingNumber.ToUpperInvariant()}";
            if (cache.TryGetValue(cacheKey, out TrackingResult cachedResult))
                return cachedResult;

            var requestBody = new
            {
                carrier = carrier.ToDisplayString(),
                trackingNumbers = new[] { normalizedTrackingNumber }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "v1/track")
            {
                Content = JsonContent.Create(requestBody)
            };

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ApiKey);

            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

            response.EnsureSuccessStatusCode();

            var trackingResponse = await response.Content.ReadFromJsonAsync<TrackingResponse>(cancellationToken);
            var results = trackingResponse?.Data?.Results;
            if (trackingResponse?.Success != true || results is null || results.Count == 0)
                throw new HttpRequestException("The tracking provider returned no shipment result.");

            var result = results[0];
            cache.Set(cacheKey, result, TimeSpan.FromMinutes(15));
            return result;
        }
    }
}

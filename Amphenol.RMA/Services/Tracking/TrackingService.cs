using Amphenol.RMA.Models.Enumerations;
using Amphenol.RMA.Models.Services.Tracking;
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
    internal class TrackingService(HttpClient httpClient, IOptions<ShipmentTrackingOptions> options) : ITrackingService
    {
        public async Task<TrackingResult> TrackShipmentAsync(string trackingNumber, Carrier carrier, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(trackingNumber);

            var requestBody = new
            {
                carrier = carrier.ToDisplayString(),
                trackingNumbers = new[] { trackingNumber }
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

            return results[0];
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Services.Tracking
{
    public class TrackingData
    {
        public string? Carrier { get; init; }
        public List<TrackingResult>? Results { get; init; } = [];
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Services.Tracking
{
    public class TrackingResult
    {
        public string TrackingNumber { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public List<TrackingEvent> Events { get; init; } = [];
    }
}

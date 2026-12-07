using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Services.Tracking
{
    public class TrackingEvent
    {
        public DateTimeOffset Timestamp { get; init; }
        public string Status { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;
        public string Location { get; init; } = string.Empty;
    }
}

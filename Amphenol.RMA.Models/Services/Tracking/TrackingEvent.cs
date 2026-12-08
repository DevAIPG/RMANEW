#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Services.Tracking
{
    public class TrackingEvent
    {
        public DateTimeOffset? Timestamp { get; init; }
        public string? Status { get; init; }
        public string? Description { get; init; }
        public string? Location { get; init; }
    }
}

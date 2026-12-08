#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Services.Tracking
{
    public class TrackingResponse
    {
        public bool? Success { get; init; }
        public TrackingData? Data { get; init; }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Services.Tracking
{
    public class TrackingRequest
    {
        public string Carrier { get; set; } = string.Empty;
        public List<string> TrackingNumbers { get; set; } = [];
    }
}

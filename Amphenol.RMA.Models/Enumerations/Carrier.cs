using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Amphenol.RMA.Models.Enumerations
{
    public enum Carrier
    {
        UPS,
        FedEx
    }
    public static class CarriereExtensions
    {
        public static string ToDisplayString(this Carrier carrier)
        {
            return carrier switch
            {
                Carrier.FedEx => "fedex",
                Carrier.UPS => "ups"
            };
        }
    }
}

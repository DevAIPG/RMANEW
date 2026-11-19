using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.DTOs
{
    public class RmaRequestLineSummaryDto
    {
        public string? PartNumber { get; init; }
        public decimal Quantity { get; init; }
    }
}

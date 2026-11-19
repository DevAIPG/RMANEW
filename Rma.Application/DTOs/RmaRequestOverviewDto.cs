using RMA.Domain.Entities.M10;
using RMA.Domain.Entities.Macola;
using RMA.Domain.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.DTOs
{
    public record RmaRequestOverviewDto()
    {
        public int Id { get; init; }

        public string? RequestId { get; init; }
        public string? RmaId { get; init; }

        public string? RequestDate { get; init; }

        public string? CustomerServiceRepName { get; init; }
        public string? CustomerName { get; init; }

        public RmaDisplayStatus Status { get; init; }
        public string? Description { get; init; }

        public string? PartNumber { get; init; }
        public int Quantity { get; init; }
        public List<RmaRequestLineSummaryDto> Lines { get; init; } = [];

        public string? RequestType { get; init; }

        public decimal TotalRmaValue { get; init; }

        public string? BuildLocation { get; init; }
        public string? Approver { get; init; }
        public string? PurchaseOrderNumber { get; init; }

        public DateTime? ApprovedDate { get; init; }

        public bool CanEdit { get; init; }
        public bool CanRecall { get; init; }
        public bool CanCancel { get; init; }

        public OrderGenerationStatus OrderStatus { get; init; }

        public string? OrderNumber { get; init; }
    }
}

using RMA.Domain.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.DTOs
{
    public class RmaRequestDto
    {
        public int Id { get; set; }
        public int CustomerServiceRepId { get; set; }
        public bool CanEdit { get; set; }
        public string RequestNumber { get; set; }
        public RmaDisplayStatus Status { get; set; }
        public string? AssignedRmaNumber { get; set; }
        public string? CustomerServiceRep { get; set; }
        public string? CreatedDate { get; set; }
        public string? LocationName { get; set; }
        public decimal TotalValue { get; set; }
        public string? RequestType { get; set; }
        public string? RequestReason { get; set; }
        public string? ShortDescription { get; set; }
        public string? DetailedCustomerComplaint { get; set; }
        public string? Comments { get; set; }

        public string? CustomerName { get; set; }
        public string? CustomerNumber { get; set; }
        public string? RelatedPONumber { get; set; }
        public string? ContactName { get; set; }
        public string? ShippingLocation { get; set; }
        public string? PhoneNumber { get; set; }
        public string? FaxNumber { get; set; }
        public string? Email { get; set; }
        public string? SecondaryEmail { get; set; }

        public List<RmaLineDto> Lines { get; set; } = [];
        public List<RmaAttachmentDto> Attachments { get; set; } = [];
    }
}

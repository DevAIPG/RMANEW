using RMA.Domain.Entities.Macola;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Entities.M10
{
    public class RmaRequest
    {
        public int Id { get; set; }
        public string? RequestNumber { get; set; }
        public string? RmaId { get; set; }
        public string? Comment { get; set; }
        public string? RequestDate { get; set; }
        public string? PartNumber { get; set; }
        public bool GenerateCorrectiveActionRequest { get; set; }
        public string? PurchaseOrder { get; set; }
        public string? Complaint { get; set; }
        public string? Description { get; set; }
        public string? RequestType { get; set; }
        public double TotalValue { get; set; }
        public string? BuiltLocation { get; set; }
        public string? RMA500 { get; set; }
        public string? ShipTo { get; set; }
        public string? CustomerServiceRepName { get; set; }
        public string? SubmitStatus { get; set; }
        public string? CorrectiveActionRequestId { get; set; }
        public string? RequestStatus { get; set; }
        public string? ApproverName { get; set; }
        public string? CustomerId { get; set; }
        public string? ContactName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? ExtensionNumber { get; set; }
        public string? ContactEmail { get; set; }
        public string? FaxNumber { get; set; }
        public string? CompanyEmail { get; set; }
        public int CustomerServiceRepId { get; set; }
        public int ApproverId { get; set; }
        public string? RequestReason { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public List<RmaRequestLine>? RequestLines { get; set; } = [];
        public List<RmaRequestAttachment>? Attachments { get; set; } = [];
    }
}

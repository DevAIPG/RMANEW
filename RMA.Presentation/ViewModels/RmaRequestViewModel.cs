using Rma.Application.DTOs;
using Rma.Application.Interfaces;
using RMA.Domain.Enumerations;
using RMA.Presentation.Helpers;

namespace RMA.Presentation.ViewModels
{
    public class RmaRequestViewModel
    {
        public RmaViewModelType ViewModelType { get; private set; }
        public string? RequestNumber { get; set; }
        public RmaDisplayStatus Status { get; set; }
        public string? AssignedRmaNumber { get; set; }
        public int CustomerServiceRepId { get; set; }
        public DateTime CreationDate { get; set; }
        public List<LocationDto> Locations { get; set; } = [];
        public string? SelectedLocation { get; set; }
        public List<RequestTypeDto> RequestTypes { get; set; } = [];
        public string? SelectedRequestType { get; set; }
        public List<ReasonDto> Reasons { get; set; } = [];
        public string? SelectedReason { get; set; }
        public string? ShortDescription { get; set; }
        public string? DetailedCustomerComplaint { get; set; }
        public string? Comments { get; set; }

        public string? CustomerNumber { get; set; }
        public string? CustomerName { get; set; }
        public string? RelatedPONumber { get; set; }
        public string? ContactName { get; set; }
        public string? ShippingLocation { get; set; }
        public string? PhoneNumber { get; set; }
        public string? FaxNumber { get; set; }
        public string? Email { get; set; }
        public string? SecondaryEmail { get; set; }

        public List<RmaLineViewModel> Lines { get; set; } = [];
        public decimal TotalValue => Lines.Sum(x => x.UnitPrice * x.AuthorizedReturnQuantity);
        public List<RmaAttachmentDto> Attachments { get; set; } = [];
        public RmaRequestViewModel() : this(RmaViewModelType.New)
        {
        }

        public RmaRequestViewModel(RmaViewModelType viewModelType)
        {
            ViewModelType = viewModelType;
            RmaRequestLookupHelper.PopulateLookupData(this);

        }
    }
}

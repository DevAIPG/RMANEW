using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Options;
using Rma.Application.DTOs;
using Rma.Application.Interfaces;
using Rma.Application.Models;
using RMA.Domain.Entities.M10;
using RMA.Domain.Enumerations;
using RMA.Presentation.Helpers;
using RMA.Presentation.ViewModels;
using RMA.Domain.Constants;
using System.Net.Mail;
using System.Threading.Tasks;

namespace RMA.Presentation.Controllers
{
    public class RequestController(IOptions<CustomerServiceSettings> options, IEmployeeService employeeService, IRmaRequestRepository rmaRequestRepository, IRmaApprovalRoutingService approvalRoutingService) : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
        [HttpPost]
        public async Task<IActionResult> GetRequests([FromForm] DataTableRequest request)
        {
            try
            {
                var result = await rmaRequestRepository.GeAllAsync(
                    request.Start,
                    request.Length,
                    request.Search?.Value);

                result.Draw = request.Draw;

                return Json(result);
            }
            catch (Exception ex)
            {
                return Content(ex.ToString());
            }
        }
        public async Task<IActionResult> OverviewModal(string requestNumber)
        {
            RmaRequestDto? result = await rmaRequestRepository.GetDetailsAsync(requestNumber);

            return PartialView("Partials/_RmaOverviewModal", result);
        }
        [HttpGet]
        public async Task<IActionResult> OpenAttachment(int id)
        {
            RmaAttachmentDto attachment = await rmaRequestRepository.GetAttachmentAsync(id);

            if (attachment == null)
            {
                return NotFound();
            }

            string filePath = Path.Combine(options.Value.CustomerServiceDocumentsPath, attachment.RmaRequestId, "Attachments", attachment.FileName);


            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            FileExtensionContentTypeProvider provider = new FileExtensionContentTypeProvider();

            if (!provider.TryGetContentType(filePath, out var contentType))
            {
                contentType = "application/octet-stream";
            }

            return PhysicalFile(filePath, contentType);
        }
        public async Task<IActionResult> Edit(string requestNumber)
        {
            if (!string.IsNullOrWhiteSpace(requestNumber))
            {
                RmaRequestDto? existingRequest = await rmaRequestRepository.GetDetailsAsync(requestNumber);
                if (existingRequest is not null)
                {
                    Employee? currentCustomerSeriveRep = await employeeService.GetCurrentEmployeeAsync();

                    RmaRequestViewModel viewModel = new RmaRequestViewModel(RmaViewModelType.Edit);

                    viewModel.Comments = existingRequest.Comments;
                    viewModel.ContactName = existingRequest.ContactName;
                    viewModel.CreationDate = DateTime.UtcNow;
                    viewModel.CustomerName = existingRequest.CustomerName;
                    viewModel.CustomerServiceRepId = currentCustomerSeriveRep.Id;
                    viewModel.DetailedCustomerComplaint = existingRequest.DetailedCustomerComplaint;
                    viewModel.Email = existingRequest.Email;
                    viewModel.FaxNumber = existingRequest.FaxNumber;
                    viewModel.PhoneNumber = existingRequest.PhoneNumber;
                    viewModel.RelatedPONumber = existingRequest.RelatedPONumber;
                    viewModel.RequestNumber = existingRequest.RequestNumber;
                    viewModel.SelectedReason = existingRequest.RequestReason;
                    viewModel.SecondaryEmail = existingRequest.SecondaryEmail;
                    viewModel.SelectedLocation = existingRequest.LocationName;
                    viewModel.ShippingLocation = existingRequest.ShippingLocation;
                    viewModel.ShortDescription = existingRequest.ShortDescription;
                    viewModel.Status = existingRequest.Status;

                    return View(viewModel);
                }
            }

            return View(new RmaRequestViewModel(RmaViewModelType.Edit));
        }
        public IActionResult New()
        {
            RmaRequestViewModel viewModel = new(RmaViewModelType.New);

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RmaRequestViewModel model, string submitAction)
        {
            var isSubmit = string.Equals(submitAction, "submit", StringComparison.OrdinalIgnoreCase);
            if (submitAction is not ("save" or "submit"))
            {
                ModelState.AddModelError(string.Empty, "Choose Save Draft or Submit RMA.");
            }

            if (string.IsNullOrWhiteSpace(model.SelectedLocation))
                ModelState.AddModelError(nameof(model.SelectedLocation), "Build location is required.");
            else if (!model.Locations.Any(x => x.Id == model.SelectedLocation))
                ModelState.AddModelError(nameof(model.SelectedLocation), "Select a valid build location.");

            if (isSubmit)
            {
                if (model.Lines is null || model.Lines.Count == 0)
                    ModelState.AddModelError(nameof(model.Lines), "Add at least one returned item before submitting.");

                Require(model.CustomerNumber, nameof(model.CustomerNumber), "Customer number is required.");
                Require(model.ShippingLocation, nameof(model.ShippingLocation), "Ship to location is required.");
                Require(model.ContactName, nameof(model.ContactName), "Contact name is required.");
                Require(model.PhoneNumber, nameof(model.PhoneNumber), "Phone number is required.");
                Require(model.Email, nameof(model.Email), "A valid email address is required.");
                Require(model.SelectedRequestType, nameof(model.SelectedRequestType), "Request type is required.");
                Require(model.SelectedReason, nameof(model.SelectedReason), "Reason is required.");
                Require(model.DetailedCustomerComplaint, nameof(model.DetailedCustomerComplaint), "Customer complaint is required.");

                if (!string.IsNullOrWhiteSpace(model.SelectedRequestType) && !model.RequestTypes.Any(x => x.Description == model.SelectedRequestType))
                    ModelState.AddModelError(nameof(model.SelectedRequestType), "Select a valid request type.");
                if (!string.IsNullOrWhiteSpace(model.SelectedReason) && !model.Reasons.Any(x => x.Description == model.SelectedReason))
                    ModelState.AddModelError(nameof(model.SelectedReason), "Select a valid reason.");

                if (!string.IsNullOrWhiteSpace(model.Email) && !MailAddress.TryCreate(model.Email, out _))
                    ModelState.AddModelError(nameof(model.Email), "Enter a valid email address.");
            }

            var employee = await employeeService.GetCurrentEmployeeAsync();
            if (employee is null)
                return Forbid();

            if (!ModelState.IsValid)
            {
                RmaRequestLookupHelper.PopulateLookupData(model);
                ViewData["ValidationErrors"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
                return View("New", model);
            }

            var request = new RmaRequest
            {
                RequestDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                RequestStatus = RmaStatus.Pending,
                SubmitStatus = isSubmit ? RmaStatus.Submitted : RmaStatus.NotSubmitted,
                CustomerServiceRepId = employee.EmployeeId,
                CustomerServiceRepName = employee.FullName,
                BuiltLocation = model.Locations.Single(x => x.Id == model.SelectedLocation).Description,
                RequestType = model.SelectedRequestType,
                RequestReason = model.SelectedReason,
                Description = model.ShortDescription,
                Complaint = model.DetailedCustomerComplaint,
                PurchaseOrder = model.RelatedPONumber,
                CustomerId = model.CustomerNumber,
                ContactName = model.ContactName,
                ShipTo = model.ShippingLocation,
                PhoneNumber = model.PhoneNumber,
                FaxNumber = model.FaxNumber,
                ContactEmail = model.Email,
                CompanyEmail = model.SecondaryEmail,
                TotalValue = (double)model.TotalValue,
                RequestLines = (model.Lines ?? []).Select((line, index) => new RmaRequestLine
                {
                    RequestLineSequence = index + 1,
                    InvoiceNumber = line.SelectedInvoice,
                    InvoiceLineSequence = (short)line.SelectedInvoiceLineSequence,
                    PartNumber = line.SelectedPartNumber,
                    Location = line.SelectedBuiltLocation,
                    Quantity = line.AuthorizedReturnQuantity,
                    UnitCost = line.UnitCost,
                    UnitPrice = line.UnitPrice,
                    Action = line.SelectedAction,
                    ReturnCode = line.SelectedReturnCode,
                    GenerateCar = line.GenerateCar
                }).ToList()
            };

            if (isSubmit)
            {
                try
                {
                    await approvalRoutingService.AssignForSubmissionAsync(request);
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                    RmaRequestLookupHelper.PopulateLookupData(model);
                    ViewData["ValidationErrors"] = new[] { ex.Message };
                    return View("New", model);
                }
            }

            var requestNumber = await rmaRequestRepository.CreateAsync(request);
            TempData["SuccessMessage"] = isSubmit
                ? $"RMA request {requestNumber} was submitted."
                : $"RMA request {requestNumber} was saved as a draft.";
            return RedirectToAction(nameof(Index));

            void Require(string? value, string key, string message)
            {
                if (string.IsNullOrWhiteSpace(value))
                    ModelState.AddModelError(key, message);
            }
        }
        
    }
}

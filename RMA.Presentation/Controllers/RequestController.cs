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

        [HttpGet]
        public async Task<IActionResult> GetInvoiceLines(string customerNumber, string invoiceNumber)
        {
            if (string.IsNullOrWhiteSpace(customerNumber) || string.IsNullOrWhiteSpace(invoiceNumber))
                return BadRequest("Enter a customer and invoice number.");

            var lines = await rmaRequestRepository.GetInvoiceLinesAsync(customerNumber, invoiceNumber);
            return Json(lines);
        }

        [HttpGet]
        public async Task<IActionResult> ValidatePartNumber(string partNumber)
        {
            if (string.IsNullOrWhiteSpace(partNumber))
                return BadRequest("Enter a part number.");

            var exists = await rmaRequestRepository.ItemExistsAsync(partNumber);
            return Json(new { exists });
        }

        [HttpGet]
        public async Task<IActionResult> GetReturnCodes()
        {
            return Json(await rmaRequestRepository.GetReturnCodesAsync());
        }
        public async Task<IActionResult> Edit(string requestNumber)
        {
            if (!string.IsNullOrWhiteSpace(requestNumber))
            {
                RmaRequestDto? existingRequest = await rmaRequestRepository.GetDetailsAsync(requestNumber);
                if (existingRequest is not null)
                {
                    if (!existingRequest.CanEdit)
                        return Forbid();

                    RmaRequestViewModel viewModel = new RmaRequestViewModel(RmaViewModelType.Edit);

                    viewModel.Comments = existingRequest.Comments;
                    viewModel.ContactName = existingRequest.ContactName;
                    viewModel.CreationDate = DateTime.TryParse(existingRequest.CreatedDate, out var createdDate) ? createdDate : DateTime.MinValue;
                    viewModel.CustomerName = existingRequest.CustomerName;
                    viewModel.CustomerNumber = existingRequest.CustomerNumber;
                    viewModel.CustomerServiceRepId = existingRequest.CustomerServiceRepId;
                    viewModel.DetailedCustomerComplaint = existingRequest.DetailedCustomerComplaint;
                    viewModel.Email = existingRequest.Email;
                    viewModel.FaxNumber = existingRequest.FaxNumber;
                    viewModel.PhoneNumber = existingRequest.PhoneNumber;
                    viewModel.RelatedPONumber = existingRequest.RelatedPONumber;
                    viewModel.RequestNumber = existingRequest.RequestNumber;
                    viewModel.SelectedRequestType = existingRequest.RequestType;
                    viewModel.SelectedReason = existingRequest.RequestReason;
                    viewModel.SecondaryEmail = existingRequest.SecondaryEmail;
                    viewModel.SelectedLocation = viewModel.Locations
                        .FirstOrDefault(x => x.Description == existingRequest.LocationName)?.Id;
                    viewModel.ShippingLocation = existingRequest.ShippingLocation;
                    viewModel.ShortDescription = existingRequest.ShortDescription;
                    viewModel.Status = existingRequest.Status;
                    viewModel.Lines = existingRequest.Lines.Select(x => new RmaLineViewModel
                    {
                        Id = x.Id,
                        SelectedInvoice = x.Invoice,
                        SelectedInvoiceLineSequence = x.InvoiceLineSequence,
                        SelectedPartNumber = x.PartNumber,
                        SelectedAction = x.Action,
                        SelectedBuiltLocation = x.BuiltLocation,
                        AuthorizedReturnQuantity = x.AuthorizedReturnQuantity,
                        UnitPrice = x.UnitPrice,
                        UnitCost = x.UnitCost,
                        SelectedReturnCode = x.ReturnCode,
                        GenerateCar = x.WasCarGenerated
                    }).ToList();
                    viewModel.Attachments = existingRequest.Attachments;

                    return View(viewModel);
                }
            }

            return NotFound();
        }
        public IActionResult New()
        {
            RmaRequestViewModel viewModel = new(RmaViewModelType.New);

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Create(RmaRequestViewModel model, string submitAction)
            => SaveRequestAsync(model, submitAction, updateExisting: false);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Edit(RmaRequestViewModel model, string submitAction)
            => SaveRequestAsync(model, submitAction, updateExisting: true);

        private async Task<IActionResult> SaveRequestAsync(RmaRequestViewModel model, string submitAction, bool updateExisting)
        {
            model.Lines ??= [];
            model.Attachments ??= [];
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

            if (model.Lines?.Any(x => x.AuthorizedReturnQuantity < 1 || decimal.Truncate(x.AuthorizedReturnQuantity) != x.AuthorizedReturnQuantity) == true)
                ModelState.AddModelError(nameof(model.Lines), "Returned item quantities must be whole numbers greater than zero.");
            if (model.Lines?.Any(x => x.UnitPrice < 0 || x.UnitCost < 0) == true)
                ModelState.AddModelError(nameof(model.Lines), "Unit price and unit cost cannot be negative.");

            if (updateExisting && string.IsNullOrWhiteSpace(model.RequestNumber))
                ModelState.AddModelError(nameof(model.RequestNumber), "The request number is required to save edits.");

            var employee = await employeeService.GetCurrentEmployeeAsync();
            if (employee is null)
                return Forbid();

            if (!ModelState.IsValid)
            {
                RmaRequestLookupHelper.PopulateLookupData(model);
                ViewData["ValidationErrors"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
                return View(updateExisting ? "Edit" : "New", model);
            }

            RmaRequestDto? existingRequest = null;
            if (updateExisting)
            {
                existingRequest = await rmaRequestRepository.GetDetailsAsync(model.RequestNumber!);
                if (existingRequest is null)
                    return NotFound();
                if (!existingRequest.CanEdit)
                    return Forbid();

                var submittedLineIds = model.Lines?.Select(x => x.Id).OrderBy(x => x).ToArray() ?? [];
                var storedLineIds = existingRequest.Lines.Select(x => x.Id).OrderBy(x => x).ToArray();
                var submittedExistingLineIds = submittedLineIds.Where(x => x > 0).ToArray();
                if (submittedLineIds.Any(x => x < 0 || (x > 0 && !storedLineIds.Contains(x))) ||
                    submittedExistingLineIds.Distinct().Count() != submittedExistingLineIds.Length)
                {
                    ModelState.AddModelError(nameof(model.Lines), "One or more returned items do not belong to the saved request.");
                    RmaRequestLookupHelper.PopulateLookupData(model);
                    ViewData["ValidationErrors"] = new[] { "One or more returned items do not belong to the saved request." };
                    return View("Edit", model);
                }

                foreach (var line in model.Lines!)
                {
                    if (line.Id == 0)
                        continue;

                    var storedLine = existingRequest.Lines.Single(x => x.Id == line.Id);
                    line.SelectedInvoice = storedLine.Invoice;
                    line.SelectedInvoiceLineSequence = storedLine.InvoiceLineSequence;
                    line.SelectedPartNumber = storedLine.PartNumber;
                    line.SelectedAction = storedLine.Action;
                    line.SelectedBuiltLocation = storedLine.BuiltLocation;
                    line.UnitPrice = storedLine.UnitPrice;
                    line.UnitCost = storedLine.UnitCost;
                    line.SelectedReturnCode = storedLine.ReturnCode;
                    line.GenerateCar = storedLine.WasCarGenerated;
                }
            }

            List<LookupOptionDto> validReturnCodes = model.Lines.Count > 0
                ? await rmaRequestRepository.GetReturnCodesAsync()
                : [];
            foreach (var line in model.Lines)
            {
                if (line.SelectedAction != "C")
                    ModelState.AddModelError(nameof(model.Lines), "Select a valid returned item action.");
                if (!model.Locations.Any(x => x.Id == line.SelectedBuiltLocation))
                    ModelState.AddModelError(nameof(model.Lines), "Select a valid returned item build location.");
                if (!validReturnCodes.Any(x => x.Value == line.SelectedReturnCode))
                    ModelState.AddModelError(nameof(model.Lines), "Select a valid return code for every returned item.");

                if (string.IsNullOrWhiteSpace(line.SelectedPartNumber))
                {
                    ModelState.AddModelError(nameof(model.Lines), "Every returned item needs a part number.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(line.SelectedInvoice) || line.SelectedInvoice.Trim() == "0")
                {
                    line.SelectedInvoice = null;
                    line.SelectedInvoiceLineSequence = 0;
                    if (!await rmaRequestRepository.ItemExistsAsync(line.SelectedPartNumber))
                        ModelState.AddModelError(nameof(model.Lines), $"Part number '{line.SelectedPartNumber}' was not found in ERP.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(model.CustomerNumber))
                {
                    ModelState.AddModelError(nameof(model.CustomerNumber), "Customer number is required for invoice-based items.");
                    continue;
                }

                var invoiceLines = await rmaRequestRepository.GetInvoiceLinesAsync(model.CustomerNumber!, line.SelectedInvoice);
                var invoiceLine = invoiceLines.FirstOrDefault(x => x.Sequence == line.SelectedInvoiceLineSequence);
                if (invoiceLine is null || !string.Equals(invoiceLine.PartNumber, line.SelectedPartNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    ModelState.AddModelError(nameof(model.Lines), $"Invoice line {line.SelectedInvoiceLineSequence} for invoice {line.SelectedInvoice} is invalid.");
                    continue;
                }

                line.UnitCost = invoiceLine.UnitCost;
                if (line.UnitPrice < 0.01m || line.UnitCost < 0.01m)
                    ModelState.AddModelError(nameof(model.Lines), "Invoice item price and cost must be greater than zero.");
            }

            if (!ModelState.IsValid)
            {
                RmaRequestLookupHelper.PopulateLookupData(model);
                ViewData["ValidationErrors"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
                return View(updateExisting ? "Edit" : "New", model);
            }

            var request = new RmaRequest
            {
                RequestNumber = updateExisting ? model.RequestNumber : null,
                RequestDate = DateTime.Now.ToString("MM/dd/yyyy"),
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
                    Id = updateExisting ? line.Id : 0,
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
                    return View(updateExisting ? "Edit" : "New", model);
                }
            }

            string requestNumber;
            if (updateExisting)
            {
                try
                {
                    await rmaRequestRepository.UpdateAsync(model.RequestNumber!, request);
                    requestNumber = model.RequestNumber!;
                }
                catch (KeyNotFoundException)
                {
                    return NotFound();
                }
                catch (UnauthorizedAccessException)
                {
                    return Forbid();
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                    RmaRequestLookupHelper.PopulateLookupData(model);
                    ViewData["ValidationErrors"] = new[] { ex.Message };
                    return View("Edit", model);
                }
            }
            else
            {
                requestNumber = await rmaRequestRepository.CreateAsync(request);
            }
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

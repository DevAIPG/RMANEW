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
using System.Threading.Tasks;

namespace RMA.Presentation.Controllers
{
    public class RequestController(IOptions<CustomerServiceSettings> options, IEmployeeService employeeService, IRmaRequestRepository rmaRequestRepository) : Controller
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
        
    }
}

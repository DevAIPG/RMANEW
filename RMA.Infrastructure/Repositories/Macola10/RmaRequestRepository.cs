using Azure.Core;
using Microsoft.EntityFrameworkCore;
using Rma.Application.DTOs;
using Rma.Application.Interfaces;
using Rma.Application.Models;
using RMA.Domain.Constants;
using RMA.Domain.Entities.M10;
using RMA.Domain.Entities.Macola;
using RMA.Infrastructure.Persistence.Macola;
using RMA.Infrastructure.Persistence.Macola10;
using RMA.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Repositories.Macola10
{
    internal class RmaRequestRepository(Macola10DbContext m10Db, MacolaDbContext macolaDb, IEmployeeService employeeService, IRmaRequestRules rules) : IRmaRequestRepository
    {
        public async Task<string> CreateAsync(RmaRequest request)
        {
            m10Db.RmaRequests.Add(request);
            await m10Db.SaveChangesAsync();

            request.RequestNumber = $"8{request.Id}";
            await m10Db.SaveChangesAsync();

            return request.RequestNumber!;
        }

        public async Task UpdateAsync(string requestNumber, RmaRequest changes)
        {
            var employee = await employeeService.GetCurrentEmployeeAsync();
            if (employee is null)
                throw new UnauthorizedAccessException("Current employee could not be found.");

            var request = await m10Db.RmaRequests
                .Include(x => x.RequestLines)
                .FirstOrDefaultAsync(x => x.RequestNumber == requestNumber);

            if (request is null)
                throw new KeyNotFoundException($"RMA request '{requestNumber}' was not found.");
            if (!rules.CanEdit(request, employee))
                throw new UnauthorizedAccessException("You are not allowed to edit this RMA request.");

            request.BuiltLocation = changes.BuiltLocation;
            request.RequestType = changes.RequestType;
            request.RequestReason = changes.RequestReason;
            request.Description = changes.Description;
            request.Complaint = changes.Complaint;
            request.PurchaseOrder = changes.PurchaseOrder;
            request.CustomerId = changes.CustomerId;
            request.ContactName = changes.ContactName;
            request.ShipTo = changes.ShipTo;
            request.PhoneNumber = changes.PhoneNumber;
            request.FaxNumber = changes.FaxNumber;
            request.ContactEmail = changes.ContactEmail;
            request.CompanyEmail = changes.CompanyEmail;
            request.SubmitStatus = changes.SubmitStatus;
            request.RequestStatus = changes.RequestStatus;
            request.ApproverId = changes.ApproverId;
            request.ApproverName = changes.ApproverName;
            request.RMA500 = changes.RMA500;

            var existingLines = request.RequestLines ?? [];
            var changedLines = changes.RequestLines ?? [];
            var existingLineIds = existingLines.Select(x => x.Id).ToHashSet();
            var changedExistingLineIds = changedLines.Where(x => x.Id > 0).Select(x => x.Id).ToList();
            if (changedLines.Any(x => x.Id < 0 || (x.Id > 0 && !existingLineIds.Contains(x.Id))) ||
                changedExistingLineIds.Distinct().Count() != changedExistingLineIds.Count)
            {
                throw new InvalidOperationException("The submitted items do not belong to this request.");
            }

            var removedLines = existingLines.Where(x => !changedExistingLineIds.Contains(x.Id)).ToList();
            if (removedLines.Count > 0)
                m10Db.Set<RmaRequestLine>().RemoveRange(removedLines);

            var retainedLines = existingLines.Where(x => changedExistingLineIds.Contains(x.Id)).ToList();
            foreach (var existingLine in retainedLines)
            {
                var changedLine = changedLines.Single(x => x.Id == existingLine.Id);
                existingLine.Quantity = changedLine.Quantity;
            }

            var newLines = changedLines.Where(x => x.Id == 0).ToList();
            foreach (var newLine in newLines)
                newLine.RmaRequest = request;

            request.RequestLines = retainedLines.Concat(newLines).ToList();
            for (var index = 0; index < request.RequestLines.Count; index++)
                request.RequestLines[index].RequestLineSequence = index + 1;
            request.TotalValue = (double)request.RequestLines.Sum(x => x.Quantity * x.UnitPrice);

            await m10Db.SaveChangesAsync();
        }

        public async Task<List<InvoiceLineLookupDto>> GetInvoiceLinesAsync(string customerNumber, string invoiceNumber)
        {
            var invoice = invoiceNumber.Trim().PadLeft(8, ' ');
            var customer = customerNumber.Trim().PadLeft(20, ' ');

            return await macolaDb.InvoiceHistoryLines
                .AsNoTracking()
                .Where(x => x.InvoiceNumber == invoice && x.CustomerNumber == customer)
                .OrderBy(x => x.InvoiceLineSequence)
                .Select(x => new InvoiceLineLookupDto
                {
                    Sequence = x.InvoiceLineSequence,
                    PartNumber = x.ItemNumber.Trim(),
                    Description = x.Description,
                    Location = x.Location,
                    UnitPrice = x.UnitPrice ?? 0,
                    UnitCost = x.UnitCost ?? 0
                })
                .ToListAsync();
        }

        public Task<bool> ItemExistsAsync(string partNumber)
        {
            var normalizedPartNumber = partNumber.Trim();
            return macolaDb.InventoryItems
                .AsNoTracking()
                .AnyAsync(x => x.ItemNumber.Trim() == normalizedPartNumber);
        }

        public async Task<List<LookupOptionDto>> GetReturnCodesAsync()
        {
            return await macolaDb.ReturnCodeOptions
                .AsNoTracking()
                .Where(x => x.Type == "R")
                .OrderBy(x => x.Code)
                .Select(x => new LookupOptionDto
                {
                    Value = x.Code.Trim(),
                    Label = x.Description
                })
                .ToListAsync();
        }

        public async Task<DataTableResponse<RmaRequestOverviewDto>> GeAllAsync(int start, int length, string? search)
        {
            var currentEmployee = await employeeService.GetCurrentEmployeeAsync();

            if (currentEmployee == null)
            {
                throw new UnauthorizedAccessException(
                    "Current employee could not be found.");
            }

            IQueryable<RmaRequest> query = m10Db.RmaRequests
                .AsNoTracking()
                .Include(x => x.RequestLines);

            query = query.Where(x =>
                x.SubmitStatus != RmaStatus.NotSubmitted ||
                x.RequestStatus != RmaStatus.Pending ||
                x.CustomerServiceRepId == currentEmployee.EmployeeId);

            var totalRecords = await query.CountAsync();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.Trim();

                var matchingCustomerIds = await macolaDb.Customers
                    .AsNoTracking()
                    .Where(c =>
                        c.Name != null &&
                        EF.Functions.Like(c.Name, $"%{search}%"))
                    .Select(c => c.CustomerNumber!.Trim())
                    .ToListAsync();

                var isRequestNumberSearch =
                    int.TryParse(search, out var requestNumber);

                query = query.Where(x =>
                    (isRequestNumberSearch &&
                     x.RequestNumber == requestNumber.ToString()) ||

                    EF.Functions.Like(x.RmaId ?? "", $"%{search}%") ||
                    EF.Functions.Like(x.CustomerServiceRepName ?? "", $"%{search}%") ||
                    EF.Functions.Like(x.Description ?? "", $"%{search}%") ||
                    EF.Functions.Like(x.RequestType ?? "", $"%{search}%") ||
                    EF.Functions.Like(x.BuiltLocation ?? "", $"%{search}%") ||
                    EF.Functions.Like(x.ApproverName ?? "", $"%{search}%") ||
                    EF.Functions.Like(x.PartNumber ?? "", $"%{search}%") ||

                    matchingCustomerIds.Contains(
                        (x.CustomerId ?? string.Empty).Trim()) ||

                    x.RequestLines.Any(line =>
                        EF.Functions.Like(
                            line.PartNumber ?? "",
                            $"%{search}%")));
            }

            var filteredRecords = await query.CountAsync();

            var requests = await query
                .OrderByDescending(x => x.RequestNumber)
                .Skip(start)
                .Take(length)
                .ToListAsync();

            //-----------------------------------------
            // Customer Lookup
            //-----------------------------------------

            var customerIds = requests
                .Select(x => x.CustomerId?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToHashSet();

            var customers = await macolaDb.Customers
                .AsNoTracking()
                .Where(x => x.CustomerNumber != null)
                .Select(x => new
                {
                    CustomerNumber = x.CustomerNumber!.Trim(),
                    CustomerName = x.Name
                })
                .Where(x => customerIds.Contains(x.CustomerNumber))
                .ToDictionaryAsync(
                    x => x.CustomerNumber,
                    x => x.CustomerName);

            //-----------------------------------------
            // RMA Numbers
            //-----------------------------------------

            var rmaNumbers = requests
                .Select(x => x.RmaId?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            //-----------------------------------------
            // Received Materials Lookup
            //-----------------------------------------

            var receivedLines = (await macolaDb.RmaLines
                    .AsNoTracking()
                    .Where(x => x.RmaNumber != null && rmaNumbers.Contains(x.RmaNumber.Trim()))
                    .ToListAsync())
                .GroupBy(x => x.RmaNumber.Trim())
                .ToDictionary(
                    x => x.Key,
                    x => x.ToList());

            //-----------------------------------------
            // Order Lookup
            //-----------------------------------------

            var orders = (await macolaDb.Orders
                    .AsNoTracking()
                    .Where(x => x.RmaNumber != null && rmaNumbers.Contains(x.RmaNumber.Trim()))
                    .Select(x => new
                    {
                        RmaNumber = x.RmaNumber.Trim(),
                        x.OrderNumber
                    })
                    .ToListAsync())
                .GroupBy(x => x.RmaNumber)
                .ToDictionary(
                    x => x.Key,
                    x => x.First().OrderNumber);

            //-----------------------------------------
            // DTOs
            //-----------------------------------------

            var dtos = requests
                .Select(request =>
                {
                    var customerId = request.CustomerId?.Trim();
                    var rmaNumber = request.RmaId?.Trim() ?? string.Empty;

                    customers.TryGetValue(customerId ?? string.Empty, out var customerName);
                    receivedLines.TryGetValue(rmaNumber, out var foundReceivedLines);
                    orders.TryGetValue(rmaNumber, out var generatedOrder);

                    return MapToDto(request, customerName, currentEmployee, foundReceivedLines, generatedOrder);
                })
                .ToList();

            return new DataTableResponse<RmaRequestOverviewDto>
            {
                RecordsTotal = totalRecords,
                RecordsFiltered = filteredRecords,
                Data = dtos
            };
        }

        public async Task<RmaAttachmentDto?> GetAttachmentAsync(int attachmentId)
        {
            return await m10Db.RmaRequestAttachments
                .AsNoTracking()
                .Where(a => a.Id == attachmentId)
                .Select(x => new RmaAttachmentDto
                {
                    Id = x.Id,
                    FileName = x.FileName,
                    RmaRequestId = x.RmaRequest.RequestNumber
                })
                .FirstOrDefaultAsync();
        }

        public async Task<RmaRequestDto?> GetDetailsAsync(string requestNumber)
        {
            var request = await m10Db.RmaRequests
                .AsNoTracking()
                .Include(x => x.RequestLines)
                .Include(x => x.Attachments)
                .FirstOrDefaultAsync(x => x.RequestNumber == requestNumber);

            if (request is null) return null;

            var currentEmployee = await employeeService.GetCurrentEmployeeAsync();

            var customer = await macolaDb.Customers
                .AsNoTracking()
                .Where(x => x.CustomerNumber.Trim() == request.CustomerId)
                .FirstOrDefaultAsync();


            return new RmaRequestDto
            {
                Id = request.Id,
                CustomerServiceRepId = request.CustomerServiceRepId,
                CanEdit = currentEmployee is not null && rules.CanEdit(request, currentEmployee),
                RequestNumber = request.RequestNumber,
                Status = rules.GetDisplayStatus(request),
                AssignedRmaNumber = request.RmaId,
                CustomerServiceRep = request.CustomerServiceRepName,
                CreatedDate = request.RequestDate,
                LocationName = request.BuiltLocation,
                TotalValue = (decimal)request.TotalValue,
                RequestType = request.RequestType,
                RequestReason = request.RequestReason,
                ShortDescription = request.Description,
                DetailedCustomerComplaint = request.Complaint,
                Comments = request.Comment,

                CustomerName = customer?.Name,
                CustomerNumber = request.CustomerId,
                RelatedPONumber = request.PurchaseOrder,
                ContactName = request.ContactName,
                ShippingLocation = request.ShipTo,
                PhoneNumber = request?.PhoneNumber ?? "---",
                FaxNumber = request?.FaxNumber ?? "---",
                Email = request.ContactEmail ?? "---",
                SecondaryEmail = request.CompanyEmail ?? "---",

                Lines = request.RequestLines.Select(x => new RmaLineDto
                {
                    Id = x.Id,
                    Action = x.Action,
                    AuthorizedReturnQuantity = x.Quantity,
                    BuiltLocation = x.Location,
                    Invoice = x.InvoiceNumber,
                    InvoiceLineSequence = x.InvoiceLineSequence,
                    PartNumber = x.PartNumber,
                    ReturnCode = x.ReturnCode,
                    UnitCost = x.UnitCost,
                    UnitPrice = x.UnitPrice,
                    WasCarGenerated = x.GenerateCar
                }).ToList(),

                Attachments = request.Attachments.Select(x => new RmaAttachmentDto
                {
                    Id = x.Id,
                    FileName = x.FileName
                }).ToList()
            };
        }
        private RmaRequestOverviewDto MapToDto(RmaRequest request, string? customerName, Employee currentEmployee, List<RmaLine>? receivedLines, string? generatedOrder)
        {
            return new RmaRequestOverviewDto
            {
                Id = request.Id,
                RequestId = request.RequestNumber,
                RmaId = request.RmaId,
                RequestDate = request.RequestDate,
                CustomerName = customerName,
                CustomerServiceRepName = request.CustomerServiceRepName,
                Status = rules.GetDisplayStatus(request),
                PartNumber = request.RequestLines?.Any() == true ?
                    string.Join("; ", request.RequestLines
                    .Select(x => x.PartNumber)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct()) : request.PartNumber,
                Description = request.Description,
                Quantity = (int)(request.RequestLines?.Sum(x => x.Quantity) ?? 0),
                Lines = request.RequestLines?
                    .Select(x => new RmaRequestLineSummaryDto
                    {
                        PartNumber = x.PartNumber,
                        Quantity = x.Quantity
                    })
                    .ToList() ?? [],
                RequestType = request.RequestType,
                TotalRmaValue = (decimal)request.TotalValue,
                BuildLocation = request.BuiltLocation,
                Approver = request.ApproverName,
                PurchaseOrderNumber = request.PurchaseOrder,
                ApprovedDate = request.ApprovedDate,

                CanEdit = rules.CanEdit(request, currentEmployee),
                CanCancel = rules.CanCancel(request, currentEmployee),
                CanRecall = rules.CanRecall(request, currentEmployee),

                OrderStatus = rules.GetOrderStatus(request, generatedOrder, receivedLines),
                OrderNumber = generatedOrder
            };
        }
    }
}

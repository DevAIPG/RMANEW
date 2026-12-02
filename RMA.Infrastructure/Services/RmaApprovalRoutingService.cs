using Microsoft.EntityFrameworkCore;
using Rma.Application.Interfaces;
using RMA.Domain.Constants;
using RMA.Domain.Entities.M10;
using RMA.Domain.Enumerations;
using RMA.Infrastructure.Persistence.Macola;
using RMA.Infrastructure.Persistence.Macola10;

namespace RMA.Infrastructure.Services
{
    internal sealed class RmaApprovalRoutingService(Macola10DbContext m10Db, MacolaDbContext macolaDb)
        : IRmaApprovalRoutingService
    {
        private const int SystemApproverId = -4;

        public async Task AssignForSubmissionAsync(RmaRequest request)
        {
            var lines = request.RequestLines ?? [];
            if (lines.Count == 0)
                throw new InvalidOperationException("At least one returned item is required before submitting.");

            request.TotalValue = (double)lines.Sum(x => x.Quantity * x.UnitPrice);
            request.RMA500 = lines.Any(x => x.UnitPrice > 500) ? "Yes" : "No";

            var requiresCustomerServiceReview = lines.Any(x =>
                (string.IsNullOrWhiteSpace(x.InvoiceNumber) || x.InvoiceNumber.Trim() == "0") &&
                x.UnitPrice < x.UnitCost);

            if (requiresCustomerServiceReview)
            {
                await AssignApproverAsync(request, RmaRoleType.CustomerServiceManager);
                request.SubmitStatus = RmaStatus.CsReviewRequired;
                request.RequestStatus = RmaStatus.Pending;
                return;
            }

            var approvalValue = await GetApprovalValueAsync(request);
            var role = GetNormalApprovalRole(request, approvalValue);
            if (role is null)
            {
                request.ApproverId = SystemApproverId;
                request.ApproverName = "System";
                request.SubmitStatus = RmaStatus.Submitted;
                request.RequestStatus = RmaStatus.AutoApproved;
                return;
            }

            await AssignApproverAsync(request, role.Value,
                role == RmaRoleType.QualityManager ? request.BuiltLocation : null);
            request.SubmitStatus = RmaStatus.Submitted;
            request.RequestStatus = RmaStatus.Pending;
        }

        private async Task<double> GetApprovalValueAsync(RmaRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.CustomerId))
                throw new InvalidOperationException("Customer number is required for approval routing.");

            var currency = await macolaDb.Customers
                .AsNoTracking()
                .Where(x => x.CustomerNumber != null &&
                            x.CustomerNumber.Trim() == request.CustomerId.Trim())
                .Select(x => x.Currency)
                .FirstOrDefaultAsync();

            if (currency is null)
                throw new InvalidOperationException($"Customer '{request.CustomerId}' was not found.");

            if (!string.Equals(currency.Trim(), "CNY", StringComparison.OrdinalIgnoreCase))
                return request.TotalValue;

            var latestRate = await macolaDb.ExchangeRates
                .AsNoTracking()
                .Where(x => x.SourceCurrency == "USD")
                .OrderByDescending(x => x.Date)
                .FirstOrDefaultAsync();

            if (latestRate is null || latestRate.ExchangeRate == 0)
                throw new InvalidOperationException("A valid USD exchange rate could not be found.");

            return request.TotalValue / latestRate.ExchangeRate;
        }

        private static RmaRoleType? GetNormalApprovalRole(RmaRequest request, double approvalValue)
        {
            if (request.RequestType == "DISTY SCRAP ALLOWANCE")
                return approvalValue < 5000 && request.RMA500 == "No"
                    ? null
                    : RmaRoleType.GeneralManager;

            if (approvalValue >= 5000)
                return RmaRoleType.GeneralManager;

            return RmaRoleType.QualityManager;
        }

        private async Task AssignApproverAsync(RmaRequest request, RmaRoleType role, string? location = null)
        {
            var approverRole = await m10Db.Set<RmaUserRole>()
                .AsNoTracking()
                .Include(x => x.Employee)
                .Where(x => x.IsActive && x.RmaRoleId == (int)role)
                .Where(x => location == null || x.Location == location)
                .OrderBy(x => x.EmployeeResId)
                .FirstOrDefaultAsync();

            if (approverRole?.Employee is null)
            {
                var description = location is null ? role.ToString() : $"{role} for {location}";
                throw new InvalidOperationException($"No active employee is assigned to the {description} approval role.");
            }

            request.ApproverId = approverRole.Employee.EmployeeId;
            request.ApproverName = approverRole.Employee.FullName;
        }
    }
}

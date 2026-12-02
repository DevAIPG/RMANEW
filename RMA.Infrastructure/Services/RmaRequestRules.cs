using Azure.Core;
using Rma.Application.Interfaces;
using RMA.Domain.Constants;
using RMA.Domain.Entities.M10;
using RMA.Domain.Entities.Macola;
using RMA.Domain.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Infrastructure.Services
{
    internal class RmaRequestRules : IRmaRequestRules
    {
        private static bool HasRole(Employee employee, RmaRoleType role) => employee.UserRole?.RmaRoleId == (int)role;

        private static bool IsIT(Employee employee) => HasRole(employee, RmaRoleType.IT);

        private static bool IsPrivilegedUser(Employee employee) => HasRole(employee, RmaRoleType.IT) ||
                                                                   HasRole(employee, RmaRoleType.CustomerServiceManager) ||
                                                                   HasRole(employee, RmaRoleType.CustomerServiceSupervisor);

        private static bool IsDraft(RmaRequest request) => request.SubmitStatus == RmaStatus.NotSubmitted && request.RequestStatus == RmaStatus.Pending;

        private static bool IsSubmitted(RmaRequest request) => request.SubmitStatus == RmaStatus.Submitted ||
                                                               request.SubmitStatus == RmaStatus.CsReviewRequired;

        private static bool IsPendingApproval(RmaRequest request) => request.RequestStatus == RmaStatus.Pending;
        private static bool IsEditableState(RmaRequest request) => IsDraft(request) ||
                                                                   request.RequestStatus == RmaStatus.Rejected ||
                                                                   request.RequestStatus == RmaStatus.Remarked;

        private static bool IsCancelableState(RmaRequest request) => request.RequestStatus != RmaStatus.Approved &&
                                                                     request.RequestStatus != RmaStatus.AutoApproved &&
                                                                     request.RequestStatus != RmaStatus.Canceled;

        public bool CanApprove(RmaRequest request, Employee employee) => IsSubmitted(request) &&
                                                                         IsPendingApproval(request) &&
                                                                         (IsIT(employee) || request.ApproverId == employee.EmployeeId);

        public bool CanEdit(RmaRequest request, Employee employee) => IsEditableState(request) &&
                                                                      (IsIT(employee) || request.CustomerServiceRepId == employee.EmployeeId);

        public bool CanRecall(RmaRequest request, Employee employee) => IsSubmitted(request) &&
                                                                        IsPendingApproval(request) &&
                                                                        (IsIT(employee) || request.CustomerServiceRepId == employee.EmployeeId);

        public bool CanCancel(RmaRequest request, Employee employee)
        {
            var isOwner = request.CustomerServiceRepId == employee.EmployeeId;

            return (IsEditableState(request) && isOwner) || (IsCancelableState(request) && IsPrivilegedUser(employee));
        }

        public RmaDisplayStatus GetDisplayStatus(RmaRequest request)
        {
            if (IsDraft(request))
            {
                return RmaDisplayStatus.Draft;
            }

            if (request.RequestStatus == RmaStatus.AutoApproved)
            {
                return RmaDisplayStatus.Approved;
            }

            return request.RequestStatus switch
            {
                RmaStatus.Pending => RmaDisplayStatus.Pending,
                RmaStatus.Approved => RmaDisplayStatus.Approved,
                RmaStatus.Rejected => RmaDisplayStatus.Rejected,
                RmaStatus.Remarked => RmaDisplayStatus.Remarked,
                RmaStatus.Canceled => RmaDisplayStatus.Canceled,
                _ => throw new InvalidOperationException(
                    $"Unsupported status '{request.RequestStatus}'.")
            };
        }

        public OrderGenerationStatus GetOrderStatus(RmaRequest request, string? orderNumber, IEnumerable<RmaLine>? receivedLines)
        {
            if (!string.IsNullOrWhiteSpace(orderNumber))
            {
                return OrderGenerationStatus.Generated;
            }

            if (request.RequestStatus != RmaStatus.Approved &&
                request.RequestStatus != RmaStatus.AutoApproved)
            {
                return OrderGenerationStatus.None;
            }

            if (receivedLines != null && HasReceivedAllRequiredMaterial(receivedLines))
            {
                return OrderGenerationStatus.Available;
            }

            return OrderGenerationStatus.AwaitingMaterial;
        }
        private static bool HasReceivedAllRequiredMaterial(IEnumerable<RmaLine> lines)
        {
            var result = lines.Any() && lines.All(x => x.ReturnedQuantity > 0);

            return result;
        }
    }
}

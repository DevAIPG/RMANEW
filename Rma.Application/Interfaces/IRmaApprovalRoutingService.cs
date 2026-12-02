using RMA.Domain.Entities.M10;

namespace Rma.Application.Interfaces
{
    public interface IRmaApprovalRoutingService
    {
        Task AssignForSubmissionAsync(RmaRequest request);
    }
}

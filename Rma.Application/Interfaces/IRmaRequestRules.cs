using RMA.Domain.Entities.M10;
using RMA.Domain.Entities.Macola;
using RMA.Domain.Enumerations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rma.Application.Interfaces
{
    public interface IRmaRequestRules
    {
        bool CanEdit(RmaRequest request, Employee employee);
        bool CanCancel(RmaRequest request, Employee employee);
        bool CanRecall(RmaRequest request, Employee employee);
        bool CanApprove(RmaRequest request, Employee employee);
        RmaDisplayStatus GetDisplayStatus(RmaRequest request);
        OrderGenerationStatus GetOrderStatus(RmaRequest request, string? orderNumber, IEnumerable<RmaLine>? receivedLines);
    }
}

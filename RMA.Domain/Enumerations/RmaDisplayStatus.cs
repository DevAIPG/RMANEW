using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Enumerations
{
    public enum RmaDisplayStatus
    {
        Draft,
        Pending,
        Approved,
        Rejected,
        Remarked,
        Canceled
    }
}

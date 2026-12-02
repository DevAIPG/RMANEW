using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RMA.Domain.Constants
{
    public static class RmaStatus
    {
        public const string NotSubmitted = "Not Submitted";
        public const string Submitted = "Submitted";
        public const string CsReviewRequired = "CS Review Required";

        public const string Pending = "Pending";
        public const string AutoApproved = "Auto-Approved";
        public const string Rejected = "Rejected";
        public const string Approved = "Approved";
        public const string Canceled = "Canceled";
        public const string Draft = "Draft";
        public const string Remarked = "Remarked";
    }
}

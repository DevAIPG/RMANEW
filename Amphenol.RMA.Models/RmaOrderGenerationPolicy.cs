namespace Amphenol.RMA.Models
{
    public static class RmaOrderGenerationPolicy
    {
        public static bool CanGenerateOrder(bool hasUsername, bool isRequester,
            bool hasCustomerServiceManagerRole, bool hasCustomerServiceSupervisorRole, bool hasItRole)
        {
            return hasUsername && (isRequester || hasCustomerServiceManagerRole
                || hasCustomerServiceSupervisorRole || hasItRole);
        }
    }
}

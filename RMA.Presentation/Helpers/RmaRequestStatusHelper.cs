namespace RMA.Presentation.Helpers
{
    public class RmaRequestStatusHelper
    {
        public static string GetStatusClass(string requestStatus)
        {
            return requestStatus switch
            {
                "Approved" or "Auto-Approved" => "bg-success",
                "Pending" => "bg-warning",
                "Canceled" => "bg-secondary",
                "Rejected" or "Remarked" => "bg-danger",
                _ => "bg-info"
            };
        }
    }
}

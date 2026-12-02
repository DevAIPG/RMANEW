using Rma.Application.DTOs;
using RMA.Presentation.ViewModels;

namespace RMA.Presentation.Helpers
{
    public class RmaRequestLookupHelper
    {
        public static void PopulateLookupData(RmaRequestViewModel model)
        {
            model.Locations = GetLocations();
            model.Reasons = GetReasons();
            model.RequestTypes = GetRequestTypes();
        }
        private static List<LocationDto> GetLocations()
        {
            return
            [
                new() { Id = "ERM", Description = "Endicott", LineDisplayValue = "ERM - Endicott RMA"},
                new() { Id = "MRM", Description = "Mesa", LineDisplayValue = "MRM - Mesa RMA"},
                new() { Id = "NRM", Description = "Nogales", LineDisplayValue = "NRM - Nogales RMA"}
            ];
        }
        private static List<ReasonDto> GetReasons()
        {
            return
            [
                new() { Description = "Billing Error"},
                new() { Description = "Buyback"},
                new() { Description = "Contractual Return/Stock"},
                new() { Description = "Marcomco-op"},
                new() { Description = "Price Adjustment"},
                new() { Description = "Price Protection"},
                new() { Description = "Quality Issues - END"},
                new() { Description = "Quality Issues - NG"},
                new() { Description = "Scrap Allowance"},
                new() { Description = "Ship and Debits"},
                new() { Description = "Shipping Error"},
            ];
        }
        private static List<RequestTypeDto> GetRequestTypes()
        {
            return
            [
                new() { Description = "CREDIT ONLY"},
                new() { Description = "DISTY SCRAP ALLOWANCE"},
                new() { Description = "VALUE ADD RMA"}
            ];
        }
    }
}

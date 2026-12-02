namespace RMA.Domain.Entities.Macola
{
    public class ExchangeRate
    {
        public int Id { get; set; }
        public string? SourceCurrency { get; set; }
        public string? TargetCurrency { get; set; }
        public DateTime? Date { get; set; }
        public double ExchangeRate { get; set; }
    }
}

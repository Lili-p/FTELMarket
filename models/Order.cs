namespace FTELMarket.Models;

public class Order
{
    public int Id { get; set; }
    public Guid ExternalId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid CustomerExternalId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public int LinesCount { get; set; }
}
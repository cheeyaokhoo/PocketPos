namespace PocketPos.Models;

public class Order
{
    public int Id { get; set; }
    public Guid? SaleRequestId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "Completed";
    public List<OrderItem> Items { get; set; } = [];
    public Payment? Payment { get; set; }
}

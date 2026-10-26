namespace PocketPos.Models;

public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string Method { get; set; } = "Cash";
    public string Status { get; set; } = "Paid";
    public decimal Amount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ConfirmedAt { get; set; }
    public Order Order { get; set; } = null!;
}

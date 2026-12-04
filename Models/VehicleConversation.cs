using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class VehicleConversation
{
    public int Id { get; set; }
    public int CarListingId { get; set; }
    public CarListing CarListing { get; set; } = null!;
    [Required] public string BuyerId { get; set; } = string.Empty;
    public ApplicationUser Buyer { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<VehicleMessage> Messages { get; set; } = new List<VehicleMessage>();
}

public class VehicleMessage
{
    public int Id { get; set; }
    public int VehicleConversationId { get; set; }
    public VehicleConversation VehicleConversation { get; set; } = null!;
    [Required] public string SenderId { get; set; } = string.Empty;
    public ApplicationUser Sender { get; set; } = null!;
    [Required, MaxLength(2000)] public string Body { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
}

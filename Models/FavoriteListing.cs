namespace AutoVerifyMVC.Models;

public class FavoriteListing
{
    public int Id { get; set; }
    public string BuyerId { get; set; } = string.Empty;
    public int CarListingId { get; set; }
    public CarListing CarListing { get; set; } = null!;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

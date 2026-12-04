using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models;

public class CarListing
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string SeedKey { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Make { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Model { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Trim { get; set; } = string.Empty;

    public int ModelYear { get; set; }

    public decimal Price { get; set; }

    public int MileageKm { get; set; }

    public int? EngineCapacityCc { get; set; }

    [MaxLength(100)] public string Location { get; set; } = string.Empty;
    [MaxLength(40)] public string BodyType { get; set; } = string.Empty;

    public bool IsImported { get; set; }

    public bool IsFourWheelDrive { get; set; }

    public bool IsHighEndCategory { get; set; }

    public bool IsElectricVehicle { get; set; }

    [Required, MaxLength(100)]
    public string Engine { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Transmission { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string FuelType { get; set; } = "Petrol";

    [Required, MaxLength(1500)]
    public string Description { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string ImagePath { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string Status { get; set; } = "Available";

    public bool IsSeedData { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string? SellerId { get; set; }
    public ApplicationUser? Seller { get; set; }
    public ICollection<CarListingImage> Images { get; set; } = new List<CarListingImage>();
}

public class CarListingImage
{
    public int Id { get; set; }
    public int CarListingId { get; set; }
    public CarListing CarListing { get; set; } = null!;
    [Required, MaxLength(300)] public string Path { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

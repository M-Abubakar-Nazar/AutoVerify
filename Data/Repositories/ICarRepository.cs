using AutoVerifyMVC.Models;

namespace AutoVerifyMVC.Data.Repositories;

public interface ICarRepository
{
    Task<CarListingPageViewModel> GetPublicListingsAsync(
        string? searchTerm, string? priceRange, int skip, int take, CancellationToken cancellationToken = default,
        CarSearchFilters? filters = null);

    Task<IReadOnlyList<CarStatusViewModel>> GetPublicStatusesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CarListingViewModel>> GetSellerListingsAsync(
        string sellerId, CancellationToken cancellationToken = default);

    Task<CarListing?> FindByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<CarListing?> FindOwnedForEditAsync(int id, string sellerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CarListingImage>> GetOwnedListingImagesAsync(int id, string sellerId, CancellationToken cancellationToken = default);
    Task<bool> SaveListingEditsAsync(CarListing listing, CancellationToken cancellationToken = default);

    Task<bool> UpdateStatusAsync(
        int id, string sellerId, string status, CancellationToken cancellationToken = default);

    Task<bool> UpdateEngineCapacityAsync(
        int id, string sellerId, int engineCapacityCc, CancellationToken cancellationToken = default);

    Task<int> CreateAsync(CarListing listing, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<int>> GetFavoriteListingIdsAsync(string buyerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CarListingViewModel>> GetFavoriteListingsAsync(string buyerId, CancellationToken cancellationToken = default);
    Task<bool> ToggleFavoriteAsync(int listingId, string buyerId, CancellationToken cancellationToken = default);
}

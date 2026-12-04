namespace AutoVerifyMVC.Services;

public interface IListingImageService
{
    Task<(bool Succeeded, string Message, IReadOnlyList<string> Paths)> AddImagesAsync(int listingId, string sellerId, IReadOnlyList<IFormFile> files, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string Message)> DeleteImageAsync(int imageId, string sellerId, CancellationToken cancellationToken = default);
}

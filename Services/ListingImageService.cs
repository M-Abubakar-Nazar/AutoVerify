using AutoVerifyMVC.Data;
using AutoVerifyMVC.Data.Repositories;
using AutoVerifyMVC.Models;
using Microsoft.EntityFrameworkCore;

namespace AutoVerifyMVC.Services;

public sealed class ListingImageService(ApplicationDbContext db, IWebHostEnvironment environment) : IListingImageService
{
    private const int MaxPerImage = 5 * 1024 * 1024;
    private const int MaxImagesPerListing = 8;

    public async Task<(bool Succeeded, string Message, IReadOnlyList<string> Paths)> AddImagesAsync(
        int listingId, string sellerId, IReadOnlyList<IFormFile> files, CancellationToken cancellationToken = default)
    {
        var selected = files.Where(file => file is not null && file.Length > 0).ToList();
        if (selected.Count == 0) return (true, "No new photos were selected.", []);
        if (selected.Count > MaxImagesPerListing) return (false, "Upload no more than 8 images at a time.", []);
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        var listing = await db.CarListings.Include(item => item.Images)
            .FirstOrDefaultAsync(item => item.Id == listingId && item.SellerId == sellerId && item.Status != "Removed", cancellationToken);
        if (listing is null) return (false, "Listing not found or not owned by this seller.", []);
        if (listing.Images.Count + selected.Count > MaxImagesPerListing)
            return (false, $"A vehicle can have at most {MaxImagesPerListing} uploaded images.", []);

        var prepared = new List<(byte[] Bytes, string Extension)>();
        foreach (var file in selected)
        {
            if (file.Length > MaxPerImage) return (false, "Each image must be 5 MB or smaller.", []);
            await using var stream = file.OpenReadStream();
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            var bytes = buffer.ToArray();
            if (!TryImageExtension(bytes, out var extension)
                || !string.Equals(file.ContentType, extension switch
                {
                    ".jpg" => "image/jpeg",
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    _ => string.Empty
                }, StringComparison.OrdinalIgnoreCase))
                return (false, "Only valid JPEG, PNG, or WebP image content is accepted.", []);
            prepared.Add((bytes, extension));
        }

        var relativeDirectory = Path.Combine("uploads", "listings", listingId.ToString());
        var directory = Path.GetFullPath(Path.Combine(environment.WebRootPath, relativeDirectory));
        Directory.CreateDirectory(directory);
        var diskFiles = new List<string>();
        var paths = new List<string>();
        try
        {
            foreach (var (bytes, extension) in prepared)
            {
                var fileName = $"{Guid.NewGuid():N}{extension}";
                var fullPath = Path.Combine(directory, fileName);
                await using (var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
                    await output.WriteAsync(bytes, cancellationToken);
                diskFiles.Add(fullPath);
                var publicPath = $"/{relativeDirectory.Replace('\\', '/')}/{fileName}";
                paths.Add(publicPath);
                listing.Images.Add(new CarListingImage { Path = publicPath, CreatedAtUtc = DateTime.UtcNow });
            }
            if (listing.ImagePath == "/assets/images/Default.png") listing.ImagePath = paths[0];
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            CarRepository.InvalidatePublicListings();
            return (true, $"{paths.Count} image(s) uploaded.", paths);
        }
        catch
        {
            foreach (var path in diskFiles)
                if (File.Exists(path)) File.Delete(path);
            throw;
        }
    }

    public async Task<(bool Succeeded, string Message)> DeleteImageAsync(int imageId, string sellerId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var image = await db.CarListingImages.Include(item => item.CarListing).ThenInclude(item => item.Images)
            .FirstOrDefaultAsync(item => item.Id == imageId && item.CarListing.SellerId == sellerId, cancellationToken);
        if (image is null) return (false, "Image not found or not owned by this seller.");
        var listing = image.CarListing;
        if (listing.ImagePath == image.Path)
            listing.ImagePath = listing.Images.Where(item => item.Id != image.Id).OrderBy(item => item.CreatedAtUtc).Select(item => item.Path).FirstOrDefault() ?? "/assets/images/Default.png";
        var diskPath = Path.GetFullPath(Path.Combine(environment.WebRootPath, image.Path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(Path.Combine(environment.WebRootPath, "uploads", "listings")) + Path.DirectorySeparatorChar;
        if (!diskPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return (false, "Invalid image path.");
        db.CarListingImages.Remove(image);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        if (File.Exists(diskPath)) File.Delete(diskPath);
        CarRepository.InvalidatePublicListings();
        return (true, "Image removed from your listing.");
    }

    private static bool TryImageExtension(byte[] bytes, out string extension)
    {
        extension = string.Empty;
        if (bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) extension = ".png";
        else if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) extension = ".jpg";
        else if (bytes.Length >= 12 && System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP") extension = ".webp";
        return extension.Length > 0;
    }
}

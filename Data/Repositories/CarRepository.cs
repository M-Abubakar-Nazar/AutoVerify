using AutoVerifyMVC.Models;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AutoVerifyMVC.Data.Repositories;

public class CarRepository(ApplicationDbContext dbContext, IMemoryCache cache) : ICarRepository
{
    private static long _publicListingsVersion;
    private static readonly string CardQuery = $$"""
        SELECT c.Id, c.Make, c.Model, c.Trim, c.ModelYear, c.Price, c.MileageKm, c.EngineCapacityCc,
               c.IsImported, c.IsFourWheelDrive, c.IsHighEndCategory, c.IsElectricVehicle,
               c.Engine, c.Transmission, c.FuelType, c.Description, c.ImagePath, c.Location, c.BodyType,
               c.Status, c.IsSeedData, c.SellerId, COALESCE(u.FullName, N'AutoVerify') AS SellerName,
               CAST(CASE WHEN activeManagedSale.Id IS NULL THEN 0 ELSE 1 END AS bit) AS IsManagedSale,
               CAST(CASE WHEN activePromotion.Id IS NULL THEN 0 ELSE 1 END AS bit) AS IsPromotionActive,
               activePromotion.EndsAtUtc AS PromotionEndsAtUtc
        FROM dbo.CarListings AS c
        LEFT JOIN dbo.AspNetUsers AS u ON u.Id = c.SellerId
        OUTER APPLY (
            SELECT TOP (1) m.Id
            FROM dbo.ManagedSaleCases AS m
            WHERE m.CarListingId = c.Id AND m.Status IN ({{PublicListingRanking.ManagedSaleStatusesSql}})
            ORDER BY m.MarketingStartedAtUtc DESC, m.Id DESC
        ) AS activeManagedSale
        OUTER APPLY (
            SELECT TOP (1) p.Id, p.EndsAtUtc
            FROM dbo.ListingPromotions AS p
            WHERE p.CarListingId = c.Id AND p.Status = N'{{PublicListingRanking.ActivePromotionStatus}}'
              AND p.StartsAtUtc <= SYSUTCDATETIME() AND p.EndsAtUtc > SYSUTCDATETIME()
              AND EXISTS (
                  SELECT 1 FROM dbo.PromotionPayments AS pp
                  WHERE pp.ListingPromotionId = p.Id
                    AND pp.Status = N'{{PublicListingRanking.SuccessfulPromotionPaymentStatus}}'
              )
            ORDER BY p.EndsAtUtc DESC
        ) AS activePromotion
        """;

    internal static readonly string PublicListingsSql = BuildPublicListingsSql(null);

    internal static string BuildPublicListingsSql(string? sortBy)
    {
        var secondaryOrder = NormalizeSortKey(sortBy) switch
        {
            "price-asc" => "c.Price ASC, c.CreatedAtUtc DESC, c.Id",
            "price-desc" => "c.Price DESC, c.CreatedAtUtc DESC, c.Id",
            "year-desc" => "c.ModelYear DESC, c.CreatedAtUtc DESC, c.Id",
            "mileage-asc" => "c.MileageKm ASC, c.CreatedAtUtc DESC, c.Id",
            _ => "c.CreatedAtUtc DESC, c.Id"
        };

        return CardQuery + Environment.NewLine + $$"""
            WHERE c.Status = N'Available'
              AND (@SearchTerm IS NULL OR c.Make LIKE @Pattern OR c.Model LIKE @Pattern OR c.Trim LIKE @Pattern)
              AND (@MinimumPrice IS NULL OR (@MinimumInclusive = 1 AND c.Price >= @MinimumPrice) OR (@MinimumInclusive = 0 AND c.Price > @MinimumPrice))
              AND (@MaximumPrice IS NULL OR (@MaximumInclusive = 1 AND c.Price <= @MaximumPrice) OR (@MaximumInclusive = 0 AND c.Price < @MaximumPrice))
              AND (@FilterMinimumPrice IS NULL OR c.Price >= @FilterMinimumPrice)
              AND (@FilterMaximumPrice IS NULL OR c.Price <= @FilterMaximumPrice)
              AND (@MinimumYear IS NULL OR c.ModelYear >= @MinimumYear)
              AND (@MaximumYear IS NULL OR c.ModelYear <= @MaximumYear)
              AND (@MinimumEngineCc IS NULL OR c.EngineCapacityCc >= @MinimumEngineCc)
              AND (@MaximumEngineCc IS NULL OR c.EngineCapacityCc <= @MaximumEngineCc)
              AND (@Location IS NULL OR c.Location LIKE N'%' + @Location + N'%')
              AND (@FuelType IS NULL OR (@FuelType = N'EV' AND c.IsElectricVehicle = 1) OR c.FuelType = @FuelType)
              AND (@Transmission IS NULL OR c.Transmission = @Transmission)
              AND (@IsImported IS NULL OR c.IsImported = @IsImported)
              AND (@BodyType IS NULL OR c.BodyType = @BodyType)
              AND (@IsFourWheelDrive IS NULL OR c.IsFourWheelDrive = @IsFourWheelDrive)
            ORDER BY {{PublicListingRanking.PriorityOrderExpression}}, {{secondaryOrder}}
            OFFSET @Skip ROWS FETCH NEXT @PageSize ROWS ONLY
            """;
    }

    internal static string NormalizeSortKey(string? sortBy) => sortBy?.Trim().ToLowerInvariant() switch
    {
        "price-asc" => "price-asc",
        "price-desc" => "price-desc",
        "year-desc" => "year-desc",
        "mileage-asc" => "mileage-asc",
        _ => "newest"
    };

    public async Task<CarListingPageViewModel> GetPublicListingsAsync(
        string? searchTerm, string? priceRange, int skip, int take, CancellationToken cancellationToken = default,
        CarSearchFilters? filters = null)
    {
        (skip, take) = NormalizePage(skip, take);
        var priceBounds = CarPriceRanges.GetBounds(priceRange);
        var normalizedSearch = string.IsNullOrWhiteSpace(searchTerm) ? string.Empty : searchTerm.Trim();
        filters ??= new CarSearchFilters();
        var normalizedSort = NormalizeSortKey(filters.SortBy);
        var normalizedFilters = new CarSearchFilters
        {
            MinimumYear = filters.MinimumYear,
            MaximumYear = filters.MaximumYear,
            MinimumEngineCc = filters.MinimumEngineCc,
            MaximumEngineCc = filters.MaximumEngineCc,
            MinimumPrice = filters.MinimumPrice,
            MaximumPrice = filters.MaximumPrice,
            Location = filters.Location?.Trim(),
            FuelType = filters.FuelType?.Trim(),
            Transmission = filters.Transmission?.Trim(),
            IsImported = filters.IsImported,
            BodyType = filters.BodyType?.Trim(),
            IsFourWheelDrive = filters.IsFourWheelDrive,
            SortBy = normalizedSort
        };
        var filterKey = string.Join('|', normalizedFilters.MinimumYear, normalizedFilters.MaximumYear,
            normalizedFilters.MinimumEngineCc, normalizedFilters.MaximumEngineCc,
            normalizedFilters.MinimumPrice, normalizedFilters.MaximumPrice, normalizedFilters.Location,
            normalizedFilters.FuelType, normalizedFilters.Transmission, normalizedFilters.IsImported,
            normalizedFilters.BodyType, normalizedFilters.IsFourWheelDrive, normalizedFilters.SortBy);
        var cacheKey = $"public-listings:{Interlocked.Read(ref _publicListingsVersion)}:{normalizedSearch}:{priceRange}:{filterKey}:{skip}:{take}";
        if (cache.TryGetValue(cacheKey, out CarListingPageViewModel? cached) && cached is not null)
            return cached;
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition(
            BuildPublicListingsSql(normalizedSort),
            new
            {
                SearchTerm = string.IsNullOrWhiteSpace(searchTerm) ? null : searchTerm.Trim(),
                Pattern = $"%{searchTerm?.Trim()}%",
                MinimumPrice = priceBounds.MinimumPrice,
                MaximumPrice = priceBounds.MaximumPrice,
                MinimumInclusive = priceBounds.MinimumInclusive,
                MaximumInclusive = priceBounds.MaximumInclusive,
                FilterMinimumPrice = normalizedFilters.MinimumPrice,
                FilterMaximumPrice = normalizedFilters.MaximumPrice,
                MinimumYear = normalizedFilters.MinimumYear,
                MaximumYear = normalizedFilters.MaximumYear,
                MinimumEngineCc = normalizedFilters.MinimumEngineCc,
                MaximumEngineCc = normalizedFilters.MaximumEngineCc,
                Location = string.IsNullOrWhiteSpace(normalizedFilters.Location) ? null : normalizedFilters.Location,
                FuelType = string.IsNullOrWhiteSpace(normalizedFilters.FuelType) ? null : normalizedFilters.FuelType,
                Transmission = string.IsNullOrWhiteSpace(normalizedFilters.Transmission) ? null : normalizedFilters.Transmission,
                IsImported = normalizedFilters.IsImported,
                BodyType = string.IsNullOrWhiteSpace(normalizedFilters.BodyType) ? null : normalizedFilters.BodyType,
                IsFourWheelDrive = normalizedFilters.IsFourWheelDrive,
                Skip = skip,
                PageSize = take + 1
            },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<CarListingViewModel>(command);
        var result = rows.AsList();
        var hasMore = result.Count > take;
        if (hasMore)
            result.RemoveAt(result.Count - 1);
        var page = new CarListingPageViewModel { Cars = result, HasMore = hasMore };
        cache.Set(cacheKey, page, TimeSpan.FromSeconds(45));
        return page;
    }

    public async Task<IReadOnlyList<CarStatusViewModel>> GetPublicStatusesAsync(
        CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition(
            "SELECT Id, Status, SellerId FROM dbo.CarListings WHERE Status <> N'Removed'",
            cancellationToken: cancellationToken);
        var rows = await connection.QueryAsync<CarStatusViewModel>(command);
        return rows.AsList();
    }

    public async Task<IReadOnlyList<CarListingViewModel>> GetSellerListingsAsync(
        string sellerId, CancellationToken cancellationToken = default)
    {
        var connection = dbContext.Database.GetDbConnection();
        var command = new CommandDefinition(
            CardQuery + Environment.NewLine + """
            WHERE c.SellerId = @SellerId
            ORDER BY c.CreatedAtUtc DESC, c.Id
            """,
            new { SellerId = sellerId }, cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<CarListingViewModel>(command);
        var listings = rows.AsList();
        if (listings.Count > 0)
        {
            var ids = listings.Select(item => item.Id).ToArray();
            var images = await dbContext.CarListingImages.AsNoTracking().Where(item => ids.Contains(item.CarListingId))
                .Select(item => new { item.CarListingId, item.Id, item.Path }).ToListAsync(cancellationToken);
            var grouped = images.GroupBy(item => item.CarListingId).ToDictionary(group => group.Key, group => group.ToList());
            foreach (var listing in listings)
            {
                var listingImages = grouped.GetValueOrDefault(listing.Id, []);
                listing.GalleryImagePaths = listingImages.Select(item => item.Path).ToList();
                listing.GalleryImages = listingImages.Select(item => new CarListingImageViewModel { Id = item.Id, Path = item.Path }).ToList();
            }
        }
        return listings;
    }

    public Task<CarListing?> FindByIdAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.CarListings.AsNoTracking().FirstOrDefaultAsync(car => car.Id == id, cancellationToken);

    public Task<CarListing?> FindOwnedForEditAsync(int id, string sellerId, CancellationToken cancellationToken = default) =>
        dbContext.CarListings.FirstOrDefaultAsync(car => car.Id == id && car.SellerId == sellerId && car.Status != "Removed", cancellationToken);

    public async Task<IReadOnlyList<CarListingImage>> GetOwnedListingImagesAsync(int id, string sellerId, CancellationToken cancellationToken = default) =>
        await dbContext.CarListingImages.AsNoTracking().Where(image => image.CarListingId == id && image.CarListing.SellerId == sellerId)
            .OrderBy(image => image.CreatedAtUtc).ToListAsync(cancellationToken);

    public async Task<bool> SaveListingEditsAsync(CarListing listing, CancellationToken cancellationToken = default)
    {
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidatePublicListings();
        return true;
    }

    public async Task<bool> UpdateStatusAsync(
        int id, string sellerId, string status, CancellationToken cancellationToken = default)
    {
        if (status == "Sold" && await dbContext.ManagedSaleCases.AnyAsync(item => item.CarListingId == id
            && item.SellerId == sellerId
            && (item.Status == "ActiveMarketing" || item.Status == "ExtendedFreePeriod"), cancellationToken))
            return false;
        var listing = await dbContext.CarListings.FirstOrDefaultAsync(
            car => car.Id == id && car.SellerId == sellerId && car.Status != "Removed", cancellationToken);
        if (listing is null)
            return false;

        listing.Status = status;
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidatePublicListings();
        return true;
    }

    public async Task<bool> UpdateEngineCapacityAsync(
        int id, string sellerId, int engineCapacityCc, CancellationToken cancellationToken = default)
    {
        if (engineCapacityCc is < 1 or > 10000)
            return false;

        var listing = await dbContext.CarListings.FirstOrDefaultAsync(
            car => car.Id == id && car.SellerId == sellerId && car.Status != "Removed", cancellationToken);
        if (listing is null)
            return false;

        listing.EngineCapacityCc = engineCapacityCc;
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidatePublicListings();
        return true;
    }

    public async Task<int> CreateAsync(CarListing listing, CancellationToken cancellationToken = default)
    {
        dbContext.CarListings.Add(listing);
        await dbContext.SaveChangesAsync(cancellationToken);
        InvalidatePublicListings();
        return listing.Id;
    }

    public async Task<IReadOnlySet<int>> GetFavoriteListingIdsAsync(string buyerId, CancellationToken cancellationToken = default) =>
        (await dbContext.FavoriteListings.AsNoTracking().Where(item => item.BuyerId == buyerId)
            .Select(item => item.CarListingId).ToListAsync(cancellationToken)).ToHashSet();

    public async Task<IReadOnlyList<CarListingViewModel>> GetFavoriteListingsAsync(string buyerId, CancellationToken cancellationToken = default) =>
        await (from favorite in dbContext.FavoriteListings.AsNoTracking()
               where favorite.BuyerId == buyerId && favorite.CarListing.Status == "Available"
               orderby favorite.CreatedAtUtc descending
               select new CarListingViewModel
               {
                   Id = favorite.CarListing.Id, Make = favorite.CarListing.Make, Model = favorite.CarListing.Model,
                   Trim = favorite.CarListing.Trim, ModelYear = favorite.CarListing.ModelYear,
                   Price = favorite.CarListing.Price, ImagePath = favorite.CarListing.ImagePath,
                   Location = favorite.CarListing.Location, Status = favorite.CarListing.Status,
                   IsFavorite = true
               }).ToListAsync(cancellationToken);

    public async Task<bool> ToggleFavoriteAsync(int listingId, string buyerId, CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        if (!await dbContext.CarListings.AnyAsync(item => item.Id == listingId && item.Status == "Available", cancellationToken))
            return false;
        var existing = await dbContext.FavoriteListings.FirstOrDefaultAsync(item => item.BuyerId == buyerId && item.CarListingId == listingId, cancellationToken);
        if (existing is null)
            dbContext.FavoriteListings.Add(new FavoriteListing { BuyerId = buyerId, CarListingId = listingId });
        else
            dbContext.FavoriteListings.Remove(existing);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return existing is null;
    }

    public static void InvalidatePublicListings() => Interlocked.Increment(ref _publicListingsVersion);

    internal static (int Skip, int Take) NormalizePage(int skip, int take) =>
        (Math.Max(0, skip), Math.Clamp(take, 1, 100));
}

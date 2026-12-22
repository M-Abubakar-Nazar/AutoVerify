using System.Diagnostics;
using AutoVerifyMVC.Data.Repositories;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AutoVerifyMVC.Models;
using AutoVerifyMVC.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AutoVerifyMVC.Controllers;

public class HomeController : Controller
{
    private const int HomePageSize = 6;
    private readonly ICarRepository _carRepository;
    private readonly ApplicationDbContext _dbContext;

    public HomeController(ICarRepository carRepository, ApplicationDbContext dbContext)
    {
        _carRepository = carRepository;
        _dbContext = dbContext;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await _carRepository.GetPublicListingsAsync(null, null, 0, HomePageSize, cancellationToken);
        await SetFavoriteIdsAsync(cancellationToken);
        return View(model);
    }

    [HttpGet, EnableRateLimiting("browse")]
    public async Task<IActionResult> SearchCars(
        string? searchTerm, string? priceRange, CarSearchFilters filters, CancellationToken cancellationToken)
    {
        var model = await _carRepository.GetPublicListingsAsync(
            searchTerm, priceRange, 0, HomePageSize, cancellationToken, filters);
        await SetFavoriteIdsAsync(cancellationToken);
        return PartialView("_HomeCarCards", model);
    }

    [HttpGet, EnableRateLimiting("browse")]
    public async Task<IActionResult> LoadMoreCars(
        string? searchTerm, string? priceRange, int skip, CarSearchFilters filters, CancellationToken cancellationToken)
    {
        if (skip < 0)
            return BadRequest();

        var model = await _carRepository.GetPublicListingsAsync(
            searchTerm, priceRange, skip, HomePageSize, cancellationToken, filters);
        await SetFavoriteIdsAsync(cancellationToken);
        return PartialView("_HomeCarCards", model);
    }

    [HttpGet]
    public async Task<IActionResult> VehicleDetails(int id, CancellationToken cancellationToken)
    {
        var vehicle = await _dbContext.CarListings.AsNoTracking()
            .Include(item => item.Images)
            .FirstOrDefaultAsync(item => item.Id == id && item.Status != "Removed", cancellationToken);
        if (vehicle is null) return NotFound();

        var isAvailable = vehicle.Status == "Available";
        var canViewReports = User.Identity?.IsAuthenticated == true;
        var reports = canViewReports
            ? await _dbContext.InspectionReports.AsNoTracking()
                .Where(item => item.CarInquiry.CarListingId == id && item.Status == "Published")
                .Include(item => item.Inspector).Include(item => item.Images)
                .OrderByDescending(item => item.InspectionDateUtc).ThenByDescending(item => item.Version)
                .ToListAsync(cancellationToken)
            : [];
        var legacyReports = canViewReports
            ? await _dbContext.CarInquiries.AsNoTracking()
                .Where(item => item.CarListingId == id && item.Status == "Completed" && !item.Reports.Any())
                .Include(item => item.Inspector).OrderByDescending(item => item.CompletedAtUtc).ToListAsync(cancellationToken)
            : [];

        decimal? estimatedFee = null;
        string? estimatedCategory = null;
        if (isAvailable && vehicle.EngineCapacityCc is > 0)
        {
            var quote = AutoVerifyMVC.Services.InspectionFeeCalculator.Calculate(vehicle);
            estimatedFee = quote.Fee;
            estimatedCategory = quote.Category;
        }

        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var hasActiveRequest = isAvailable
            && User.IsInRole("Buyer")
            && !string.IsNullOrEmpty(buyerId)
            && await _dbContext.CarInquiries.AsNoTracking().AnyAsync(item =>
                item.CarListingId == id && item.BuyerId == buyerId && item.RequestType == "Buyer"
                && item.Status != "Cancelled" && item.Status != "Completed"
                && item.Status != "SellerRejected" && item.Status != "Expired", cancellationToken);

        return View(new VehicleDetailsViewModel
        {
            Vehicle = vehicle,
            ListingImages = vehicle.Images.OrderBy(image => image.CreatedAtUtc).ToList(),
            PublishedReports = reports,
            LegacyPublishedReports = legacyReports,
            CanViewReports = canViewReports,
            EstimatedInspectionFee = estimatedFee,
            EstimatedInspectionCategory = estimatedCategory,
            HasActiveBuyerRequest = hasActiveRequest
        });
    }

    [HttpGet, EnableRateLimiting("browse")]
    public async Task<IActionResult> CarStatuses(CancellationToken cancellationToken)
    {
        var statuses = await _carRepository.GetPublicStatusesAsync(cancellationToken);
        return Json(statuses);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [HttpGet]
    public IActionResult Terms()
    {
        return View();
    }

    [AcceptVerbs("GET", "POST"), IgnoreAntiforgeryToken, ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult StatusCode(int? code)
    {
        if (code == StatusCodes.Status404NotFound)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFound");
        }

        Response.StatusCode = code ?? StatusCodes.Status500InternalServerError;
        return View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private async Task SetFavoriteIdsAsync(CancellationToken cancellationToken)
    {
        var buyerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        ViewData["FavoriteListingIds"] = string.IsNullOrEmpty(buyerId)
            ? new HashSet<int>()
            : await _carRepository.GetFavoriteListingIdsAsync(buyerId, cancellationToken);
    }
}

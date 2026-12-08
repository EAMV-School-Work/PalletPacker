using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PalletPacker.Core.Optimization;
using PalletPacker.Infrastructure.Data;
using PalletPacker.Web.Models;
using PalletPacker.Web.Models.Home;

namespace PalletPacker.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _dbContext;
    private readonly OrderPackingPlanGenerator _planGenerator;

    public HomeController(AppDbContext dbContext, OrderPackingPlanGenerator planGenerator)
    {
        _dbContext = dbContext;
        _planGenerator = planGenerator;
    }

    public async Task<IActionResult> Index()
    {
        return View(await BuildIndexModelAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(GeneratePackingPlanViewModel input)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", await BuildIndexModelAsync(input.SelectedOrderId, input.Settings));
        }

        var order = await _dbContext.Orders
            .AsNoTracking()
            .Include(candidate => candidate.Elements)
                .ThenInclude(element => element.AllowedPalletTypes)
            .SingleOrDefaultAsync(candidate => candidate.Id == input.SelectedOrderId);

        if (order is null)
        {
            ModelState.AddModelError(nameof(input.SelectedOrderId), "Den valgte ordre blev ikke fundet.");
            return View("Index", await BuildIndexModelAsync(input.SelectedOrderId, input.Settings));
        }

        var definitions = await _dbContext.PalletDefinitions
            .AsNoTracking()
            .OrderBy(definition => definition.Id)
            .ToListAsync();

        var settings = new PalletOptimizationSettings
        {
            MaxPackedPalletHeightMm = input.Settings.MaxPackedPalletHeightMm ?? PalletOptimizationDefaults.MaxPackedPalletHeightMm,
            MaxPackedPalletLengthMm = input.Settings.MaxPackedPalletLengthMm ?? PalletOptimizationDefaults.MaxPackedPalletLengthMm,
            MaxPackedPalletWeightKg = input.Settings.MaxPackedPalletWeightKg ?? PalletOptimizationDefaults.MaxPackedPalletWeightKg,
            MinElementSpacingMm = input.Settings.MinElementSpacingMm ?? PalletOptimizationDefaults.MinElementSpacingMm,
            MaxLayers = input.Settings.MaxLayers ?? PalletOptimizationDefaults.MaxLayers,
            MaxStackingHeightMm = input.Settings.MaxStackingHeightMm ?? PalletOptimizationDefaults.MaxStackingHeightMm,
            MaxStackedElementWeightKg = input.Settings.MaxStackedElementWeightKg,
            MaxRotationWeightKg = input.Settings.MaxRotationWeightKg,
            AllowRotationAboveMaxHeight = input.Settings.AllowRotationAboveMaxHeight,
            MaxTotalStackedElementOverhangPercent = input.Settings.MaxTotalStackedElementOverhangPercent ?? PalletOptimizationDefaults.MaxTotalStackedElementOverhangPercent,
            MaxStackWeightPercentOfElementOwnWeight = input.Settings.MaxStackWeightPercentOfElementOwnWeight ??
                                                       PalletOptimizationDefaults.MaxStackWeightPercentOfElementOwnWeight,
            MaxHeightWidthFactor = input.Settings.MaxHeightWidthFactor ?? PalletOptimizationDefaults.MaxHeightWidthFactor
        };

        var result = _planGenerator.Generate(order, definitions, settings);
        return View("Index", await BuildIndexModelAsync(
            order.Id,
            input.Settings,
            PackingPlanResultMapper.Map(result, order.Elements)));
    }

    private async Task<HomeIndexViewModel> BuildIndexModelAsync(
        string? selectedOrderId = null,
        OptimizationSettingsViewModel? settings = null,
        OrderPackingPlanResultViewModel? result = null)
    {
        var orders = await _dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Elements)
            .OrderBy(order => order.Id)
            .ToListAsync();

        return new HomeIndexViewModel
        {
            Orders = orders.Select(order => new OrderSelectionViewModel
            {
                Id = order.Id,
                ElementCount = order.Elements.Count,
                TotalWeightKg = order.Elements.Sum(element => element.WeightKg),
                SeriesSummary = string.Join(
                    ", ",
                    order.Elements
                        .Select(element => element.Series)
                        .Distinct()
                        .OrderBy(series => series))
            }).ToArray(),
            SelectedOrderId = selectedOrderId,
            Settings = settings ?? new OptimizationSettingsViewModel(),
            GenerationResult = result
        };
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}

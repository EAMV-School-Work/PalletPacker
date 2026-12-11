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
            .Include(definition => definition.PalletType)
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
        var displayResult = PackingPlanResultMapper.Map(result, order.Elements);
        var plan = PackingPlanPersistenceMapper.Create(
            result,
            displayResult,
            definitions.ToDictionary(definition => definition.Id),
            settings);

        _dbContext.PackingPlans.Add(plan);
        await _dbContext.SaveChangesAsync();

        return RedirectToAction(nameof(PackingPlan), new { id = plan.PackingPlanId });
    }

    [HttpGet]
    public async Task<IActionResult> PackingPlans()
    {
        var plans = await _dbContext.PackingPlans
            .AsNoTracking()
            .Include(plan => plan.Pallets)
                .ThenInclude(pallet => pallet.Elements)
            .Include(plan => plan.UnpackedElements)
            .OrderByDescending(plan => plan.CreatedAt)
            .ToListAsync();

        var viewModels = plans.Select(plan => new PackingPlanListItemViewModel(
                plan.PackingPlanId,
                plan.OrderId,
                plan.CreatedAt,
                plan.IsComplete,
                plan.Pallets.Any(pallet => pallet.RequiresManualPlacement),
                plan.Pallets.Count(pallet => !pallet.RequiresManualPlacement),
                plan.Pallets.Sum(pallet => pallet.Elements.Count) + plan.UnpackedElements.Count))
            .ToArray();

        return View(viewModels);
    }

    [HttpGet]
    public async Task<IActionResult> PackingPlan(int id)
    {
        var plan = await _dbContext.PackingPlans
            .AsNoTracking()
            .Include(packingPlan => packingPlan.Pallets)
                .ThenInclude(pallet => pallet.Elements)
            .Include(packingPlan => packingPlan.UnpackedElements)
            .SingleOrDefaultAsync(packingPlan => packingPlan.PackingPlanId == id);

        if (plan is null)
        {
            return NotFound();
        }

        return View(new HomeIndexViewModel
        {
            SelectedOrderId = plan.OrderId,
            GenerationResult = PackingPlanResultMapper.Map(plan),
            PackingPlanId = plan.PackingPlanId,
            PackingPlanCreatedAt = plan.CreatedAt,
            PackingPlanSettings = SavedPackingPlanSettingsMapper.Map(plan)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePackingPlan(int id)
    {
        var plan = await _dbContext.PackingPlans
            .Include(packingPlan => packingPlan.Pallets)
                .ThenInclude(pallet => pallet.Elements)
            .Include(packingPlan => packingPlan.UnpackedElements)
            .SingleOrDefaultAsync(packingPlan => packingPlan.PackingPlanId == id);

        if (plan is null)
        {
            return NotFound();
        }

        _dbContext.PackingPlans.Remove(plan);
        await _dbContext.SaveChangesAsync();

        TempData["PackingPlanMessage"] = $"Pakkeplan #{id} er slettet.";
        return RedirectToAction(nameof(PackingPlans));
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
                TotalWeightKg = order.Elements.Sum(element => element.WeightKg)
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

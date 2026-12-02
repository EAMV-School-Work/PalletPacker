using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PalletPacker.Infrastructure.Data;
using PalletPacker.Web.Models;
using PalletPacker.Web.Models.Home;

namespace PalletPacker.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _dbContext;

    public HomeController(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IActionResult> Index()
    {
        var orders = await _dbContext.Orders
            .AsNoTracking()
            .Include(order => order.Elements)
            .OrderBy(order => order.Id)
            .ToListAsync();

        var model = new HomeIndexViewModel
        {
            Orders = orders
                .Select(order => new OrderSelectionViewModel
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
                })
                .ToList()
        };

        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
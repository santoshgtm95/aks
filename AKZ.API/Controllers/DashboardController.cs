using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AKZ.API.Data;
using AKZ.API.DTOs;

namespace AKZ.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class DashboardController : ControllerBase
{
    private readonly AKZDbContext _context;

    public DashboardController(AKZDbContext context)
    {
        _context = context;
    }

    [HttpGet("stats")]
    public async Task<ActionResult<DashboardStatsDto>> GetDashboardStats()
    {
        var today = DateTime.UtcNow.Date;

        // One round trip per table instead of one per number
        var productTotals = await _context.Products
            .Where(p => p.IsActive)
            .GroupBy(p => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Active = g.Count(p => p.RemainingWeight > 0),
                Weight = g.Sum(p => p.RemainingWeight)
            })
            .FirstOrDefaultAsync();
        var totalProducts = productTotals?.Total ?? 0;
        var activeProducts = productTotals?.Active ?? 0;
        var totalInventoryWeight = productTotals?.Weight ?? 0;

        var saleTotals = await _context.Sales
            .GroupBy(s => 1)
            .Select(g => new
            {
                Count = g.Count(),
                Amount = g.Sum(s => s.Price * s.Weight),
                TodayCount = g.Count(s => s.Date.Date == today),
                TodayAmount = g.Where(s => s.Date.Date == today).Sum(s => s.Price * s.Weight)
            })
            .FirstOrDefaultAsync();
        var totalSales = saleTotals?.Count ?? 0;
        var totalSalesAmount = saleTotals?.Amount ?? 0;
        var todaySales = saleTotals?.TodayCount ?? 0;
        var todaySalesAmount = saleTotals?.TodayAmount ?? 0;

        var recentSales = await _context.Sales
            .Include(s => s.Product)
            .Include(s => s.Seller)
            .OrderByDescending(s => s.Date)
            .Take(10)
            .Select(s => new SaleDto
            {
                Id = s.Id,
                Date = s.Date,
                ProductId = s.ProductId,
                ProductMarker = s.Product.Marker,
                Marker = s.Marker,
                Unit = s.Unit,
                Weight = s.Weight,
                Price = s.Price,
                Currency = s.Currency,
                SellerId = s.SellerId,
                SellerName = s.Seller.FullName,
                TotalRemaining = s.TotalRemaining,
                Category = s.Category
            })
            .ToListAsync();

        var lowStockProducts = await _context.Products
            .Where(p => p.IsActive && p.RemainingWeight < (p.Weight * 0.2m))
            .OrderBy(p => p.RemainingWeight)
            .Take(10)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Date = p.Date,
                Packages = p.Packages,
                Marker = p.Marker,
                Unit = p.Unit,
                Weight = p.Weight,
                Price = p.Price,
                Currency = p.Currency,
                RemainingWeight = p.RemainingWeight,
                IsActive = p.IsActive
            })
            .ToListAsync();

        // Per-marker sorting stats from SingleDoubleDrawnRecords
        // Project only the needed columns instead of loading the full 5-level entity graph
        var sddRecords = await _context.SingleDoubleDrawnRecords
            .Select(s => new
            {
                Marker = s.RefinementRecord.PurifiedRecord.ProcessingRecord.Product.Marker,
                WarehouseName = s.RefinementRecord.PurifiedRecord.ProcessingRecord.Product.Warehouse != null
                    ? s.RefinementRecord.PurifiedRecord.ProcessingRecord.Product.Warehouse.Name : null,
                s.RefinementRecord.Category,
                Sorted = s.Size6 + s.Size7 + s.Size8 + s.Size9 + s.Size10 +
                         s.Size10B + s.Size12 + s.Size14 + s.Size16 + s.Size18 +
                         s.Size20 + s.Size22 + s.Size24 + s.Size26 + s.Size28 + s.SizeBar,
                s.LostWeight,
                Spoilage = s.SpoilageWeight + s.SpoilageSize,
                Returns = s.ReturnWeight + s.ReturnSize
            })
            .ToListAsync();

        var markerStats = sddRecords
            .GroupBy(s => s.Marker ?? "---")
            .Select(g =>
            {
                var first = g.First();
                var warehouseName = first.WarehouseName ?? "";
                var category = first.Category ?? "";

                var totalSorted = g.Sum(r => r.Sorted);
                var totalLost = g.Sum(r => r.LostWeight);
                var totalSpoilage = g.Sum(r => r.Spoilage);
                var totalReturns = g.Sum(r => r.Returns);

                return new MarkerSortingStatsDto
                {
                    Marker = g.Key,
                    WarehouseName = warehouseName,
                    Category = category,
                    TotalSorted = totalSorted,
                    TotalLost = totalLost,
                    TotalSpoilage = totalSpoilage,
                    TotalReturns = totalReturns,
                    RecordCount = g.Count()
                };
            })
            .OrderByDescending(m => m.TotalSorted)
            .ToList();

        // ── KPI totals (same rows the /products?all=true, /sales, /Export and /SemiExportPurchase lists return) ──
        var warehouseClaim = User.FindFirst("warehouseId")?.Value;
        int? warehouseId = int.TryParse(warehouseClaim, out var wid) ? wid : null;

        var products = _context.Products.Where(p => p.IsActive);
        if (warehouseId.HasValue) products = products.Where(p => p.WarehouseId == warehouseId);
        var inventory = await products
            .GroupBy(p => 1)
            .Select(g => new
            {
                Active = g.Count(p => p.RemainingWeight > 0),
                Remaining = g.Where(p => p.RemainingWeight > 0).Sum(p => p.RemainingWeight),
                Original = g.Sum(p => p.Weight)
            })
            .FirstOrDefaultAsync();

        // The /sales list inner-joins Product and Seller (both soft-delete filtered); keep the same rows.
        var sales = _context.Sales.Where(s => s.Product.Id == s.ProductId && s.Seller.Id == s.SellerId);
        if (warehouseId.HasValue) sales = sales.Where(s => s.Product.WarehouseId == warehouseId);
        var salesTotals = await sales
            .GroupBy(s => 1)
            .Select(g => new { Count = g.Count(), Amount = g.Sum(s => s.Weight * s.Price) })
            .FirstOrDefaultAsync();

        // /Export inner-joins Ledger (soft-delete filtered)
        var exports = _context.Exports.Where(e => e.Ledger.Id == e.LedgerId);
        var exportByLedger = await exports
            .GroupBy(e => e.Ledger.LedgerName)
            .Select(g => new
            {
                Ledger = g.Key,
                Count = g.Count(),
                Weight = g.Sum(e => e.TotalExportWeightViss),
                GrandTotal = g.Sum(e => e.GrandTotalMMK),
                Cny = g.Sum(e => e.ProductAmountCNY)
            })
            .ToListAsync();
        var recentExports = await exports
            .OrderByDescending(e => e.Date)
            .Take(8)
            .Select(e => new ExportDto
            {
                Id = e.Id,
                LedgerId = e.LedgerId,
                LedgerName = e.Ledger.LedgerName,
                Date = e.Date,
                TotalExportWeightViss = e.TotalExportWeightViss,
                GrandTotalMMK = e.GrandTotalMMK
            })
            .ToListAsync();

        var purchases = _context.SemiExportPurchases.Where(p => p.DeleteFlg == 0);
        var purchaseByColor = await purchases
            .GroupBy(p => p.Color)
            .Select(g => new { Color = g.Key, Count = g.Count(), Weight = g.Sum(p => p.TotalReceiveWeight) })
            .ToListAsync();
        var recentPurchases = await purchases
            .OrderByDescending(p => p.CreatedAt)
            .Take(8)
            .Select(r => new SemiExportPurchaseDto
            {
                Id = r.Id,
                CustomerName = r.CustomerName,
                Contact = r.Contact,
                TotalReceiveWeight = r.TotalReceiveWeight,
                ReceiveDateTime = r.ReceiveDateTime,
                Color = r.Color,
                CreatedAt = r.CreatedAt
            })
            .ToListAsync();

        var stats = new DashboardStatsDto
        {
            InventoryActiveProducts = inventory?.Active ?? 0,
            InventoryRemainingWeight = inventory?.Remaining ?? 0,
            InventoryOriginalWeight = inventory?.Original ?? 0,
            SalesCount = salesTotals?.Count ?? 0,
            SalesAmount = salesTotals?.Amount ?? 0,
            ExportCount = exportByLedger.Sum(x => x.Count),
            ExportWeightViss = exportByLedger.Sum(x => x.Weight),
            ExportGrandTotalMMK = exportByLedger.Sum(x => x.GrandTotal),
            ExportProductAmountCNY = exportByLedger.Sum(x => x.Cny),
            // Empty names fold into "Unknown", as the page did before
            ExportWeightByLedger = exportByLedger
                .GroupBy(x => string.IsNullOrEmpty(x.Ledger) ? "Unknown" : x.Ledger)
                .Select(g => new DashboardBreakdownDto { Label = g.Key, Value = g.Sum(x => x.Weight) })
                .ToList(),
            RecentExports = recentExports,
            SemiPurchaseCount = purchaseByColor.Sum(x => x.Count),
            SemiPurchaseWeight = purchaseByColor.Sum(x => x.Weight),
            SemiPurchaseWeightByColor = purchaseByColor
                .GroupBy(x => string.IsNullOrEmpty(x.Color) ? "Unknown" : x.Color)
                .Select(g => new DashboardBreakdownDto { Label = g.Key, Value = g.Sum(x => x.Weight) })
                .ToList(),
            RecentSemiPurchases = recentPurchases,

            TotalProducts = totalProducts,
            ActiveProducts = activeProducts,
            TotalInventoryWeight = totalInventoryWeight,
            TotalSales = totalSales,
            TotalSalesAmount = totalSalesAmount,
            TodaySales = todaySales,
            TodaySalesAmount = todaySalesAmount,
            RecentSales = recentSales,
            LowStockProducts = lowStockProducts,
            MarkerSortingStats = markerStats
        };

        return Ok(stats);
    }
}

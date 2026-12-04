namespace AKZ.API.DTOs;

public class SaleDto
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int ProductId { get; set; }
    public string ProductMarker { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public string Marker { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Weight { get; set; }

    public decimal PlusMinusWeight { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = string.Empty;
    public int? ExchangeRateId { get; set; }
    public decimal? ExchangeRateRate { get; set; }
    public int SellerId { get; set; }
    public string SellerName { get; set; } = string.Empty;
    public decimal TotalRemaining { get; set; }
    public string Category { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? CustomerContact { get; set; }
    public string? Remark { get; set; }
}

public class CreateSaleDto
{
    public DateTime Date { get; set; }
    public int ProductId { get; set; }
    public string Marker { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal Weight { get; set; }

    public decimal PlusMinusWeight { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "MMK";
    public int? ExchangeRateId { get; set; }
    public decimal? ExchangeRateRate { get; set; }
    public string Category { get; set; } = "General";
    public string? CustomerName { get; set; }
    public string? CustomerContact { get; set; }
    public string? Remark { get; set; }
}

public class MarkerSortingStatsDto
{
    public string Marker { get; set; } = string.Empty;
    public string WarehouseName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal TotalSorted { get; set; }
    public decimal TotalLost { get; set; }
    public decimal TotalSpoilage { get; set; }
    public decimal TotalReturns { get; set; }
    public int RecordCount { get; set; }
}

public class DashboardStatsDto
{
    public int TotalProducts { get; set; }
    public int ActiveProducts { get; set; }
    public decimal TotalInventoryWeight { get; set; }
    public int TotalSales { get; set; }
    public decimal TotalSalesAmount { get; set; }
    public int TodaySales { get; set; }
    public decimal TodaySalesAmount { get; set; }
    public List<SaleDto> RecentSales { get; set; } = new();
    public List<ProductDto> LowStockProducts { get; set; } = new();
    public List<MarkerSortingStatsDto> MarkerSortingStats { get; set; } = new();

    // Dashboard KPI totals, computed in SQL so the page doesn't download whole lists.
    // Products/sales are scoped to the user's warehouse, like /api/products and /api/sales.
    public int InventoryActiveProducts { get; set; }
    public decimal InventoryRemainingWeight { get; set; }
    public decimal InventoryOriginalWeight { get; set; }
    public int SalesCount { get; set; }
    public decimal SalesAmount { get; set; }
    public int ExportCount { get; set; }
    public decimal ExportWeightViss { get; set; }
    public decimal ExportGrandTotalMMK { get; set; }
    public decimal ExportProductAmountCNY { get; set; }
    public List<DashboardBreakdownDto> ExportWeightByLedger { get; set; } = new();
    public List<ExportDto> RecentExports { get; set; } = new();
    public int SemiPurchaseCount { get; set; }
    public decimal SemiPurchaseWeight { get; set; }
    public List<DashboardBreakdownDto> SemiPurchaseWeightByColor { get; set; } = new();
    public List<SemiExportPurchaseDto> RecentSemiPurchases { get; set; } = new();
}

public class DashboardBreakdownDto
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
}

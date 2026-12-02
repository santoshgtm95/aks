using System;

namespace AKZ.API.DTOs;

public class SemiExportRecordDto
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public int? SingleDoubleDrawnRecordId { get; set; }
    public int? SemiExportPurchaseRecordId { get; set; }

    // Parent details
    public string RefinementRecordMarker { get; set; } = string.Empty;
    public string RefinementRecordCategory { get; set; } = string.Empty;
    public string RefinementRecordWarehouseName { get; set; } = string.Empty;

    public decimal WorkerFees { get; set; }
    public string Remark { get; set; } = string.Empty;
    public int? ExchangeRateId { get; set; }
    /// <summary>The CNY→MMK rate at the time this record was saved.</summary>
    public decimal? ExchangeRateRate { get; set; }
}

public class UpsertSemiExportRecordDto
{
    public int SingleDoubleDrawnRecordId { get; set; }
    public decimal WorkerFees { get; set; }
    public string Remark { get; set; } = string.Empty;
    public int? ExchangeRateId { get; set; }
}

public class UpsertSemiExportPurchaseRecordsDto
{
    public List<int> SemiExportPurchaseRecordIds { get; set; } = new();
    public decimal WorkerFees { get; set; }
    public string Remark { get; set; } = string.Empty;
    public int? ExchangeRateId { get; set; }
}

public class SemiExportWeightBreakdownItemDto
{
    public string CategoryType { get; set; } = string.Empty;
    public string Stage { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string HowUsed { get; set; } = string.Empty;
    public decimal WeightViss { get; set; }
    public decimal WeightKg { get; set; }
}

public class SemiExportWeightBreakdownDto
{
    public List<SemiExportWeightBreakdownItemDto> Items { get; set; } = new();
}

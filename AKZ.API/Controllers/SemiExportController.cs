using AKZ.API.Data;
using AKZ.API.DTOs;
using AKZ.API.Models;
using AKZ.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AKZ.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class SemiExportController : ControllerBase
{
    private readonly AKZDbContext _context;
    private readonly ChangeNotifierService _notifier;
    public SemiExportController(AKZDbContext context, ChangeNotifierService notifier)
    {
        _context = context;
        _notifier = notifier;
    }

    [HttpGet]
    public async Task<ActionResult<List<SemiExportRecordDto>>> GetRecords()
    {
        var records = await _context.SemiExportRecords
            .Include(s => s.SingleDoubleDrawnRecord)
                .ThenInclude(sdd => sdd.RefinementRecord)
                    .ThenInclude(rr => rr.PurifiedRecord)
                        .ThenInclude(p => p.ProcessingRecord)
                            .ThenInclude(pr => pr.Product)
                                .ThenInclude(prod => prod.Warehouse)
            .Include(s => s.SemiExportPurchaseRecord)
            .Include(s => s.ExchangeRate)
            .OrderByDescending(r => r.Date)
            .ToListAsync();

        return Ok(records.Select(ToDto).ToList());
    }

    [HttpGet("by-singledoubledrawn/{id}")]
    public async Task<ActionResult<SemiExportRecordDto?>> GetBySingleDoubleDrawn(int id)
    {
        var r = await _context.SemiExportRecords
            .Include(s => s.SingleDoubleDrawnRecord)
                .ThenInclude(sdd => sdd.RefinementRecord)
                    .ThenInclude(rr => rr.PurifiedRecord)
                        .ThenInclude(p => p.ProcessingRecord)
                            .ThenInclude(pr => pr.Product)
                                .ThenInclude(prod => prod.Warehouse)
            .FirstOrDefaultAsync(x => x.SingleDoubleDrawnRecordId == id);

        if (r == null)
        {
            return Ok(null);
        }

        string marker = "";
        string category = "";
        string warehouseName = "";

        var sdd = r.SingleDoubleDrawnRecord;
        if (sdd?.RefinementRecord != null)
        {
            category = sdd.RefinementRecord.Category;

            if (sdd.RefinementRecord.PurifiedRecord?.ProcessingRecord?.Product != null)
            {
                var product = sdd.RefinementRecord.PurifiedRecord.ProcessingRecord.Product;
                marker = product.Marker;
                warehouseName = product.Warehouse?.Name ?? "";
            }
        }

        var dto = new SemiExportRecordDto
        {
            Id = r.Id,
            Date = r.Date,
            SingleDoubleDrawnRecordId = r.SingleDoubleDrawnRecordId,
            RefinementRecordMarker = marker,
            RefinementRecordCategory = category,
            RefinementRecordWarehouseName = warehouseName,
            WorkerFees = r.WorkerFees,
            Remark = r.Remark,
            ExchangeRateId = r.ExchangeRateId
        };

        return Ok(dto);
    }

    [HttpPost]
    public async Task<ActionResult<SemiExportRecordDto>> UpsertRecord([FromBody] UpsertSemiExportRecordDto dto)
    {
        var sddRecord = await _context.SingleDoubleDrawnRecords
            .Include(sdd => sdd.RefinementRecord)
                .ThenInclude(rr => rr.PurifiedRecord)
                    .ThenInclude(p => p.ProcessingRecord)
                        .ThenInclude(pr => pr.Product)
                            .ThenInclude(prod => prod.Warehouse)
            .FirstOrDefaultAsync(x => x.Id == dto.SingleDoubleDrawnRecordId);

        if (sddRecord == null)
        {
            return BadRequest(new { message = "Single Double Drawn Record not found" });
        }

        var record = await _context.SemiExportRecords
            .FirstOrDefaultAsync(x => x.SingleDoubleDrawnRecordId == dto.SingleDoubleDrawnRecordId);

        if (record == null)
        {
            record = new SemiExportRecord
            {
                Date = DateTime.UtcNow.AddHours(6.5),
                SingleDoubleDrawnRecordId = dto.SingleDoubleDrawnRecordId
            };
            _context.SemiExportRecords.Add(record);
        }

        record.WorkerFees = dto.WorkerFees;
        record.Remark = dto.Remark;
        record.ExchangeRateId = dto.ExchangeRateId;

        await _context.SaveChangesAsync();

        string marker = "";
        string category = "";
        string warehouseName = "";

        if (sddRecord.RefinementRecord != null)
        {
            category = sddRecord.RefinementRecord.Category;

            if (sddRecord.RefinementRecord.PurifiedRecord?.ProcessingRecord?.Product != null)
            {
                var product = sddRecord.RefinementRecord.PurifiedRecord.ProcessingRecord.Product;
                marker = product.Marker;
                warehouseName = product.Warehouse?.Name ?? "";
            }
        }

        var resultDto = new SemiExportRecordDto
        {
            Id = record.Id,
            Date = record.Date,
            SingleDoubleDrawnRecordId = record.SingleDoubleDrawnRecordId,
            RefinementRecordMarker = marker,
            RefinementRecordCategory = category,
            RefinementRecordWarehouseName = warehouseName,
            WorkerFees = record.WorkerFees,
            Remark = record.Remark,
            ExchangeRateId = record.ExchangeRateId
        };

        return Ok(resultDto);
    }

    [HttpPost("purchase-records")]
    public async Task<ActionResult<List<SemiExportRecordDto>>> UpsertPurchaseRecords([FromBody] UpsertSemiExportPurchaseRecordsDto dto)
    {
        if (dto.SemiExportPurchaseRecordIds == null || dto.SemiExportPurchaseRecordIds.Count == 0)
        {
            return BadRequest(new { message = "At least one purchase record is required" });
        }

        var purchaseRecords = await _context.SemiExportPurchaseRecords
            .Where(r => dto.SemiExportPurchaseRecordIds.Contains(r.Id))
            .OrderBy(r => r.Id)
            .ToListAsync();

        if (purchaseRecords.Count == 0)
        {
            return NotFound(new { message = "Purchase records not found" });
        }

        var savedRecords = new List<SemiExportRecord>();
        for (var index = 0; index < purchaseRecords.Count; index++)
        {
            var purchaseRecord = purchaseRecords[index];
            var record = await _context.SemiExportRecords
                .FirstOrDefaultAsync(x => x.SemiExportPurchaseRecordId == purchaseRecord.Id);

            if (record == null)
            {
                record = new SemiExportRecord
                {
                    Date = DateTime.UtcNow.AddHours(6.5),
                    SemiExportPurchaseRecordId = purchaseRecord.Id
                };
                _context.SemiExportRecords.Add(record);
            }

            record.SingleDoubleDrawnRecordId = null;
            record.WorkerFees = index == 0 ? dto.WorkerFees : 0;
            record.Remark = dto.Remark ?? string.Empty;
            record.ExchangeRateId = dto.ExchangeRateId;
            savedRecords.Add(record);
        }

        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        return Ok(savedRecords.Select(ToDto).ToList());
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteRecord(int id)
    {
        var record = await _context.SemiExportRecords.FindAsync(id);
        if (record == null)
        {
            return NotFound();
        }

        _context.SemiExportRecords.Remove(record);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        return NoContent();
    }

    [HttpGet("weight-breakdown")]
    public async Task<ActionResult<SemiExportWeightBreakdownDto>> GetWeightBreakdown(
        [FromQuery] string? marker = null,
        [FromQuery] string? purchaseRecordIds = null)
    {
        const decimal vissToKg = 1.633m;
        var items = new List<SemiExportWeightBreakdownItemDto>();
        var parsedPurchaseIds = (purchaseRecordIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.TryParse(s, out var id) ? (int?)id : null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToList();

        if (!string.IsNullOrWhiteSpace(marker))
        {
            var sddRecords = await _context.SingleDoubleDrawnRecords
                .Include(r => r.Worker)
                .Include(r => r.RefinementRecord)
                    .ThenInclude(rr => rr.Worker)
                .Include(r => r.RefinementRecord)
                    .ThenInclude(rr => rr.RefiningProcess)
                .Include(r => r.RefinementRecord)
                    .ThenInclude(rr => rr.PurifiedRecord)
                        .ThenInclude(p => p.ProcessingRecord)
                            .ThenInclude(pr => pr.WashGradingRecord)
                                .ThenInclude(wg => wg!.Worker)
                .Include(r => r.RefinementRecord)
                    .ThenInclude(rr => rr.PurifiedRecord)
                        .ThenInclude(p => p.ProcessingRecord)
                            .ThenInclude(pr => pr.Workers)
                                .ThenInclude(w => w.Worker)
                .Where(r => r.DeleteFlg == 0 &&
                            r.RefinementRecord != null &&
                            r.RefinementRecord.PurifiedRecord != null &&
                            r.RefinementRecord.PurifiedRecord.ProcessingRecord != null &&
                            r.RefinementRecord.PurifiedRecord.ProcessingRecord.Product != null &&
                            r.RefinementRecord.PurifiedRecord.ProcessingRecord.Product.Marker == marker)
                .ToListAsync();

            var seenWashGradingIds = new HashSet<int>();
            var seenProcessingIds = new HashSet<int>();

            foreach (var r in sddRecords)
            {
                var processingRecord = r.RefinementRecord?.PurifiedRecord?.ProcessingRecord;
                var washGradingRecord = processingRecord?.WashGradingRecord;

                // 1. Wash/Grading (deduplicated by WashGradingRecordId)
                if (washGradingRecord != null && seenWashGradingIds.Add(washGradingRecord.Id) && washGradingRecord.LostWeight > 0)
                {
                    var workerText = washGradingRecord.Worker != null ? $", Worker: {washGradingRecord.Worker.Name}" : "";
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Lost",
                        Stage = "Wash/Grading",
                        Date = washGradingRecord.Date,
                        HowUsed = $"Wash & Grading process loss ({washGradingRecord.Weight:0.###} viss processed{workerText})",
                        WeightViss = washGradingRecord.LostWeight,
                        WeightKg = Math.Round(washGradingRecord.LostWeight * vissToKg, 3)
                    });
                }

                // 2. Mess Labour (deduplicated by ProcessingRecordId)
                if (processingRecord != null && seenProcessingIds.Add(processingRecord.Id) && processingRecord.LossWeight > 0)
                {
                    var workers = processingRecord.Workers != null && processingRecord.Workers.Any()
                        ? string.Join(", ", processingRecord.Workers.Where(w => w.Worker != null).Select(w => w.Worker!.Name).Distinct())
                        : processingRecord.WorkerNames;
                    var workerText = !string.IsNullOrWhiteSpace(workers) ? $", Workers: {workers}" : "";
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Lost",
                        Stage = "Mess Labour",
                        Date = processingRecord.Date,
                        HowUsed = $"Color sorting loss ({processingRecord.TotalWeight:0.###} viss total{workerText})",
                        WeightViss = processingRecord.LossWeight,
                        WeightKg = Math.Round(processingRecord.LossWeight * vissToKg, 3)
                    });
                }

                // 3. Girdle-bush (Refinement)
                var rr = r.RefinementRecord;
                var rrLost = r.LostWeight == 0 && rr != null ? rr.LostWeight : r.LostWeight;
                var rrSpoilage = r.SpoilageWeight == 0 && rr != null ? rr.SpoilageWeight : r.SpoilageWeight;
                var rrReturn = r.ReturnWeight == 0 && rr != null ? rr.ReturnWeight : r.ReturnWeight;
                var rrCategory = rr?.Category ?? "N/A";
                var rrWorker = rr?.Worker?.Name ?? "";
                var rrDetail = $"Color: {rrCategory}{(!string.IsNullOrWhiteSpace(rrWorker) ? $", Worker: {rrWorker}" : "")}";

                if (rrLost > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Lost",
                        Stage = "Girdle-bush",
                        Date = rr?.Date ?? r.Date,
                        HowUsed = $"Refinement (Girdle-bush) lost weight ({rrDetail})",
                        WeightViss = rrLost,
                        WeightKg = Math.Round(rrLost * vissToKg, 3)
                    });
                }

                if (rrSpoilage > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Spoilage",
                        Stage = "Girdle-bush",
                        Date = rr?.RefiningProcess?.Date ?? rr?.Date ?? r.Date,
                        HowUsed = $"Refinement (Girdle-bush) spoilage weight ({rrDetail})",
                        WeightViss = rrSpoilage,
                        WeightKg = Math.Round(rrSpoilage * vissToKg, 3)
                    });
                }

                if (rrReturn > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Return",
                        Stage = "Girdle-bush",
                        Date = rr?.RefiningProcess?.Date ?? rr?.Date ?? r.Date,
                        HowUsed = $"Refinement (Girdle-bush) return weight ({rrDetail})",
                        WeightViss = rrReturn,
                        WeightKg = Math.Round(rrReturn * vissToKg, 3)
                    });
                }

                // 4. Single & Double Drawn
                var sddWorker = r.Worker?.Name ?? "";
                var sddNote = !string.IsNullOrWhiteSpace(r.Note) ? $", Note: {r.Note}" : "";
                var sddDetail = $"Color: {rrCategory}{(!string.IsNullOrWhiteSpace(sddWorker) ? $", Worker: {sddWorker}" : "")}{sddNote}";

                if (r.SingleDoubleLostWeight > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Lost",
                        Stage = "Single & Double Drawn",
                        Date = r.Date,
                        HowUsed = $"Size sorting lost weight ({sddDetail})",
                        WeightViss = r.SingleDoubleLostWeight,
                        WeightKg = Math.Round(r.SingleDoubleLostWeight * vissToKg, 3)
                    });
                }

                if (r.SpoilageSize > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Spoilage",
                        Stage = "Single & Double Drawn",
                        Date = r.Date,
                        HowUsed = $"Size sorting 2\" Spoilage ({sddDetail})",
                        WeightViss = r.SpoilageSize,
                        WeightKg = Math.Round(r.SpoilageSize * vissToKg, 3)
                    });
                }

                if (r.ReturnSize > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Return",
                        Stage = "Single & Double Drawn",
                        Date = r.Date,
                        HowUsed = $"Size sorting 2\" Return ({sddDetail})",
                        WeightViss = r.ReturnSize,
                        WeightKg = Math.Round(r.ReturnSize * vissToKg, 3)
                    });
                }
            }
        }

        if (parsedPurchaseIds.Count > 0)
        {
            var purchaseRecords = await _context.SemiExportPurchaseRecords
                .Include(r => r.SemiExportPurchaseProcessing)
                .Where(r => r.DeleteFlg == 0 && parsedPurchaseIds.Contains(r.Id))
                .OrderBy(r => r.CreatedAt)
                .ToListAsync();

            foreach (var pr in purchaseRecords)
            {
                var workerText = !string.IsNullOrWhiteSpace(pr.WorkerName) ? $", Worker: {pr.WorkerName}" : "";
                var detail = $"Customer: {pr.CustomerName}, Color: {pr.Color}{workerText}";

                if (pr.LostWeight > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Lost",
                        Stage = "Semi Export Purchase",
                        Date = pr.SemiExportPurchaseProcessing?.CreatedAt ?? pr.ReceiveDateTime,
                        HowUsed = $"Purchase processing loss ({pr.AssignWeight:0.###} viss assigned, {detail})",
                        WeightViss = pr.LostWeight,
                        WeightKg = Math.Round(pr.LostWeight * vissToKg, 3)
                    });
                }

                if (pr.LostSizeWeight > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Lost",
                        Stage = "Semi Export Purchase",
                        Date = pr.CreatedAt,
                        HowUsed = $"Purchase sorting \"Lost\" size ({detail})",
                        WeightViss = pr.LostSizeWeight,
                        WeightKg = Math.Round(pr.LostSizeWeight * vissToKg, 3)
                    });
                }

                if (pr.SpoilageWeight > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Spoilage",
                        Stage = "Semi Export Purchase",
                        Date = pr.CreatedAt,
                        HowUsed = $"Purchase sorting \"Spoilage\" size ({detail})",
                        WeightViss = pr.SpoilageWeight,
                        WeightKg = Math.Round(pr.SpoilageWeight * vissToKg, 3)
                    });
                }

                if (pr.ReturnWeight > 0)
                {
                    items.Add(new SemiExportWeightBreakdownItemDto
                    {
                        CategoryType = "Return",
                        Stage = "Semi Export Purchase",
                        Date = pr.CreatedAt,
                        HowUsed = $"Purchase sorting \"Return\" size ({detail})",
                        WeightViss = pr.ReturnWeight,
                        WeightKg = Math.Round(pr.ReturnWeight * vissToKg, 3)
                    });
                }
            }
        }

        var stageOrder = new Dictionary<string, int>
        {
            ["Wash/Grading"] = 1,
            ["Mess Labour"] = 2,
            ["Purification"] = 3,
            ["Girdle-bush"] = 4,
            ["Single & Double Drawn"] = 5,
            ["Semi Export Purchase"] = 6,
        };

        items = items
            .OrderBy(i => stageOrder.GetValueOrDefault(i.Stage, 99))
            .ThenBy(i => i.Date)
            .ToList();

        return Ok(new SemiExportWeightBreakdownDto { Items = items });
    }

    private static SemiExportRecordDto ToDto(SemiExportRecord r)
    {
        string marker = "";
        string category = "";
        string warehouseName = "";

        var sdd = r.SingleDoubleDrawnRecord;
        if (sdd?.RefinementRecord != null)
        {
            category = sdd.RefinementRecord.Category;

            if (sdd.RefinementRecord.PurifiedRecord?.ProcessingRecord?.Product != null)
            {
                var product = sdd.RefinementRecord.PurifiedRecord.ProcessingRecord.Product;
                marker = product.Marker;
                warehouseName = product.Warehouse?.Name ?? "";
            }
        }

        return new SemiExportRecordDto
        {
            Id = r.Id,
            Date = r.Date,
            SingleDoubleDrawnRecordId = r.SingleDoubleDrawnRecordId,
            SemiExportPurchaseRecordId = r.SemiExportPurchaseRecordId,
            RefinementRecordMarker = marker,
            RefinementRecordCategory = category,
            RefinementRecordWarehouseName = warehouseName,
            WorkerFees = r.WorkerFees,
            Remark = r.Remark,
            ExchangeRateId = r.ExchangeRateId,
            ExchangeRateRate = r.ExchangeRate?.Rate
        };
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AKZ.API.Data;
using AKZ.API.DTOs;
using AKZ.API.Models;
using AKZ.API.Services;

namespace AKZ.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class ProcessingController : ControllerBase
{
    private readonly AKZDbContext _context;
    private readonly ChangeNotifierService _notifier;

    public ProcessingController(AKZDbContext context, ChangeNotifierService notifier)
    {
        _context = context;
        _notifier = notifier;
    }

    private int? GetCurrentUserWarehouseId()
    {
        var claim = User.FindFirst("warehouseId")?.Value;
        if (string.IsNullOrEmpty(claim)) return null;
        return int.TryParse(claim, out var id) ? id : null;
    }

    [HttpGet]
    public async Task<ActionResult<List<ProcessingRecordDto>>> GetRecords()
    {
        var warehouseId = GetCurrentUserWarehouseId();

        var records = await _context.ProcessingRecords
            .Include(r => r.Product)
                .ThenInclude(p => p.Warehouse)
            .Include(r => r.Workers)
                .ThenInclude(w => w.Worker)
            .Where(r => warehouseId == null || r.Product.WarehouseId == warehouseId)
            .OrderByDescending(r => r.Date)
            .Select(r => new ProcessingRecordDto
            {
                Id = r.Id,
                Date = r.Date,
                ProductId = r.ProductId,
                WashGradingRecordId = r.WashGradingRecordId,
                ProductMarker = r.Product.Marker,
                WarehouseName = r.Product.Warehouse != null ? r.Product.Warehouse.Name : "",
                WorkerNames = r.WorkerNames,
                Count = r.Count,
                RemainingCount = r.RemainingCount,
                UnitWeight = r.UnitWeight,
                RedWeight = r.RedWeight,
                RedCount = r.RedCount,
                WhiteWeight = r.WhiteWeight,
                WhiteCount = r.WhiteCount,
                NaturalWeight = r.NaturalWeight,
                NaturalCount = r.NaturalCount,
                NaturalWhiteWeight = r.NaturalWhiteWeight,
                NaturalWhiteCount = r.NaturalWhiteCount,
                ArtificialWeight = r.ArtificialWeight,
                ArtificialCount = r.ArtificialCount,
                RegularWeight = r.RegularWeight,
                RegularCount = r.RegularCount,
                BlackWeight = r.BlackWeight,
                BlackCount = r.BlackCount,
                RegularExtraWeight = r.RegularExtraWeight,
                RegularExtraCount = r.RegularExtraCount,
                BlackExtraWeight = r.BlackExtraWeight,
                BlackExtraCount = r.BlackExtraCount,
                WhiteExtraWeight = r.WhiteExtraWeight,
                WhiteExtraCount = r.WhiteExtraCount,
                NaturalWhiteExtraWeight = r.NaturalWhiteExtraWeight,
                NaturalWhiteExtraCount = r.NaturalWhiteExtraCount,
                OffCutsWeight = r.OffCutsWeight,
                OffCutsCount = r.OffCutsCount,
                ReclaimedWeight = r.ReclaimedWeight,
                ReclaimedCount = r.ReclaimedCount,
                FluffWeight = r.FluffWeight,
                FluffCount = r.FluffCount,
                LossWeight = r.LossWeight,
                TotalWeight = r.TotalWeight,
                RemainingWeight = r.RemainingWeight,
                RemainingWeightKg = r.RemainingWeightKg,
                Difference = r.Difference,
                WorkerFees = r.WorkerFees,
                Workers = r.Workers.Select(w => new ProcessingRecordWorkerDto
                {
                    MessLabourWorkerId = w.MessLabourWorkerId,
                    MessLabourWorkerName = w.Worker.Name,
                    WorkerFee = w.WorkerFee
                }).ToList(),
                RemRedCount = r.RemRedCount,
                RemWhiteCount = r.RemWhiteCount,
                RemNaturalCount = r.RemNaturalCount,
                RemNaturalWhiteCount = r.RemNaturalWhiteCount,
                RemArtificialCount = r.RemArtificialCount,
                RemRegularCount = r.RemRegularCount,
                RemBlackCount = r.RemBlackCount,
                RemRegularExtraCount = r.RemRegularExtraCount,
                RemBlackExtraCount = r.RemBlackExtraCount,
                RemWhiteExtraCount = r.RemWhiteExtraCount,
                RemNaturalWhiteExtraCount = r.RemNaturalWhiteExtraCount,
                RemOffCutsCount = r.RemOffCutsCount,
                RemReclaimedCount = r.RemReclaimedCount,
                RemFluffCount = r.RemFluffCount,
                RemRedWeight = r.RemRedWeight,
                RemWhiteWeight = r.RemWhiteWeight,
                RemNaturalWeight = r.RemNaturalWeight,
                RemNaturalWhiteWeight = r.RemNaturalWhiteWeight,
                RemArtificialWeight = r.RemArtificialWeight,
                RemRegularWeight = r.RemRegularWeight,
                RemBlackWeight = r.RemBlackWeight,
                RemRegularExtraWeight = r.RemRegularExtraWeight,
                RemBlackExtraWeight = r.RemBlackExtraWeight,
                RemWhiteExtraWeight = r.RemWhiteExtraWeight,
                RemNaturalWhiteExtraWeight = r.RemNaturalWhiteExtraWeight,
                RemOffCutsWeight = r.RemOffCutsWeight,
                RemReclaimedWeight = r.RemReclaimedWeight,
                RemFluffWeight = r.RemFluffWeight,
                IsLocked = _context.PurificationProcesses.Any(p => p.ProcessingRecordId == r.Id && p.DeleteFlg == 0) ||
                           _context.PurifiedRecords.Any(pr => pr.ProcessingRecordId == r.Id && pr.DeleteFlg == 0)
            })
            .ToListAsync();

        return Ok(records);
    }

    [HttpPost]
    public async Task<ActionResult<ProcessingRecordDto>> CreateRecord([FromBody] CreateProcessingRecordDto dto)
    {
        var product = await _context.Products.FindAsync(dto.ProductId);
        if (product == null)
        {
            return BadRequest(new { message = "Product not found" });
        }

        decimal categorizedWeight = dto.RedWeight + dto.WhiteWeight +
                                    dto.NaturalWeight + dto.NaturalWhiteWeight +
                                    dto.ArtificialWeight + dto.RegularWeight + dto.BlackWeight +
                                    dto.RegularExtraWeight + dto.BlackExtraWeight + dto.WhiteExtraWeight +
                                    dto.NaturalWhiteExtraWeight + dto.OffCutsWeight + dto.ReclaimedWeight +
                                    dto.FluffWeight + dto.LossWeight;

        // If linked to a WashGradingRecord, deduct from its RemainingWeight (stored in viss)
        // Otherwise fall back to deducting from Product.RemainingWeight directly.
        if (dto.WashGradingRecordId.HasValue)
        {
            var wgRecord = await _context.WashGradingRecords.FindAsync(dto.WashGradingRecordId.Value);
            if (wgRecord == null)
                return BadRequest(new { message = "Wash/Grading record not found" });

            if (categorizedWeight > wgRecord.RemainingWeight + 0.0001m)
                return BadRequest(new { message = $"Weight exceeds washed stock remaining ({wgRecord.RemainingWeight:F4} viss)" });

            wgRecord.RemainingWeight -= categorizedWeight;
            if (Math.Abs(wgRecord.RemainingWeight) < 0.0001m) wgRecord.RemainingWeight = 0;
        }
        else
        {
            string productUnit = (product.Unit ?? "").ToLower().Trim();
            bool isProductKg = productUnit.Contains("kg") || productUnit.Contains("kilogram");
            decimal processedWeightInProductUnit = isProductKg ? Math.Round(categorizedWeight * 1.633m, 3) : categorizedWeight;

            product.RemainingWeight -= processedWeightInProductUnit;
            if (Math.Abs(product.RemainingWeight) < 0.0001m) product.RemainingWeight = 0;
        }

        var record = new ProcessingRecord
        {
            Date = dto.Date.Date.Add(DateTime.UtcNow.AddHours(6.5).TimeOfDay),
            ProductId = dto.ProductId,
            WashGradingRecordId = dto.WashGradingRecordId,
            WorkerNames = dto.WorkerNames,
            Count = dto.Count,
            RemainingCount = dto.RemainingCount,
            UnitWeight = dto.UnitWeight,
            RedWeight = dto.RedWeight,
            RedCount = dto.RedCount,
            WhiteWeight = dto.WhiteWeight,
            WhiteCount = dto.WhiteCount,
            NaturalWeight = dto.NaturalWeight,
            NaturalCount = dto.NaturalCount,
            NaturalWhiteWeight = dto.NaturalWhiteWeight,
            NaturalWhiteCount = dto.NaturalWhiteCount,
            ArtificialWeight = dto.ArtificialWeight,
            ArtificialCount = dto.ArtificialCount,
            RegularWeight = dto.RegularWeight,
            RegularCount = dto.RegularCount,
            BlackWeight = dto.BlackWeight,
            BlackCount = dto.BlackCount,
            RegularExtraWeight = dto.RegularExtraWeight,
            RegularExtraCount = dto.RegularExtraCount,
            BlackExtraWeight = dto.BlackExtraWeight,
            BlackExtraCount = dto.BlackExtraCount,
            WhiteExtraWeight = dto.WhiteExtraWeight,
            WhiteExtraCount = dto.WhiteExtraCount,
            NaturalWhiteExtraWeight = dto.NaturalWhiteExtraWeight,
            NaturalWhiteExtraCount = dto.NaturalWhiteExtraCount,
            OffCutsWeight = dto.OffCutsWeight,
            OffCutsCount = dto.OffCutsCount,
            ReclaimedWeight = dto.ReclaimedWeight,
            ReclaimedCount = dto.ReclaimedCount,
            FluffWeight = dto.FluffWeight,
            FluffCount = dto.FluffCount,
            LossWeight = dto.LossWeight,
            TotalWeight = dto.TotalWeight,
            RemainingWeight = dto.RemainingWeight,
            RemainingWeightKg = dto.RemainingWeightKg,
            Difference = dto.Difference,
            WorkerFees = dto.WorkerFees,
            Workers = dto.Workers.Select(w => new ProcessingRecordWorker
            {
                MessLabourWorkerId = w.MessLabourWorkerId,
                WorkerFee = w.WorkerFee
            }).ToList(),
            RemRedCount = dto.RedCount,
            RemWhiteCount = dto.WhiteCount,
            RemNaturalCount = dto.NaturalCount,
            RemNaturalWhiteCount = dto.NaturalWhiteCount,
            RemArtificialCount = dto.ArtificialCount,
            RemRegularCount = dto.RegularCount,
            RemBlackCount = dto.BlackCount,
            RemRegularExtraCount = dto.RegularExtraCount,
            RemBlackExtraCount = dto.BlackExtraCount,
            RemWhiteExtraCount = dto.WhiteExtraCount,
            RemNaturalWhiteExtraCount = dto.NaturalWhiteExtraCount,
            RemOffCutsCount = dto.OffCutsCount,
            RemReclaimedCount = dto.ReclaimedCount,
            RemFluffCount = dto.FluffCount,
            RemRedWeight = dto.RedWeight,
            RemWhiteWeight = dto.WhiteWeight,
            RemNaturalWeight = dto.NaturalWeight,
            RemNaturalWhiteWeight = dto.NaturalWhiteWeight,
            RemArtificialWeight = dto.ArtificialWeight,
            RemRegularWeight = dto.RegularWeight,
            RemBlackWeight = dto.BlackWeight,
            RemRegularExtraWeight = dto.RegularExtraWeight,
            RemBlackExtraWeight = dto.BlackExtraWeight,
            RemWhiteExtraWeight = dto.WhiteExtraWeight,
            RemNaturalWhiteExtraWeight = dto.NaturalWhiteExtraWeight,
            RemOffCutsWeight = dto.OffCutsWeight,
            RemReclaimedWeight = dto.ReclaimedWeight,
            RemFluffWeight = dto.FluffWeight,
        };

        _context.ProcessingRecords.Add(record);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        await _context.Entry(record).Reference(r => r.Product).LoadAsync();
        await _context.Entry(record.Product).Reference(p => p.Warehouse).LoadAsync();

        var resultDto = new ProcessingRecordDto
        {
            Id = record.Id,
            Date = record.Date,
            ProductId = record.ProductId,
            WashGradingRecordId = record.WashGradingRecordId,
            ProductMarker = record.Product.Marker,
            WarehouseName = record.Product.Warehouse != null ? record.Product.Warehouse.Name : "",
            WorkerNames = record.WorkerNames,
            Count = record.Count,
            RemainingCount = record.RemainingCount,
            UnitWeight = record.UnitWeight,
            RedWeight = record.RedWeight,
            RedCount = record.RedCount,
            WhiteWeight = record.WhiteWeight,
            WhiteCount = record.WhiteCount,
            NaturalWeight = record.NaturalWeight,
            NaturalCount = record.NaturalCount,
            NaturalWhiteWeight = record.NaturalWhiteWeight,
            NaturalWhiteCount = record.NaturalWhiteCount,
            ArtificialWeight = record.ArtificialWeight,
            ArtificialCount = record.ArtificialCount,
            RegularWeight = record.RegularWeight,
            RegularCount = record.RegularCount,
            BlackWeight = record.BlackWeight,
            BlackCount = record.BlackCount,
            RegularExtraWeight = record.RegularExtraWeight,
            RegularExtraCount = record.RegularExtraCount,
            BlackExtraWeight = record.BlackExtraWeight,
            BlackExtraCount = record.BlackExtraCount,
            WhiteExtraWeight = record.WhiteExtraWeight,
            WhiteExtraCount = record.WhiteExtraCount,
            NaturalWhiteExtraWeight = record.NaturalWhiteExtraWeight,
            NaturalWhiteExtraCount = record.NaturalWhiteExtraCount,
            OffCutsWeight = record.OffCutsWeight,
            OffCutsCount = record.OffCutsCount,
            ReclaimedWeight = record.ReclaimedWeight,
            ReclaimedCount = record.ReclaimedCount,
            FluffWeight = record.FluffWeight,
            FluffCount = record.FluffCount,
            LossWeight = record.LossWeight,
            TotalWeight = record.TotalWeight,
            RemainingWeight = record.RemainingWeight,
            RemainingWeightKg = record.RemainingWeightKg,
            Difference = record.Difference,
            WorkerFees = record.WorkerFees,
            Workers = record.Workers?.Select(w => new ProcessingRecordWorkerDto
            {
                MessLabourWorkerId = w.MessLabourWorkerId,
                WorkerFee = w.WorkerFee
            }).ToList() ?? new List<ProcessingRecordWorkerDto>()
        };

        return Ok(resultDto);
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ProcessingRecordDto>> UpdateRecord(int id, [FromBody] CreateProcessingRecordDto dto)
    {
        var record = await _context.ProcessingRecords
            .Include(r => r.Product)
            .Include(r => r.Workers)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (record == null)
            return NotFound(new { message = "Record not found" });

        bool isLocked = await _context.PurificationProcesses.AnyAsync(p => p.ProcessingRecordId == id && p.DeleteFlg == 0) ||
                        await _context.PurifiedRecords.AnyAsync(pr => pr.ProcessingRecordId == id && pr.DeleteFlg == 0);

        if (isLocked)
            return BadRequest(new { message = "ဤမှတ်တမ်းကို purification တွင် အသုံးပြုထားသောကြောင့် ပြင်ဆင်၍မရပါ (Record is used in purification and cannot be edited)" });

        var product = record.Product;
        string productUnit = (product.Unit ?? "").ToLower().Trim();
        bool isProductKg = productUnit.Contains("kg") || productUnit.Contains("kilogram");

        decimal oldCategorizedWeight = record.RedWeight + record.WhiteWeight +
                                       record.NaturalWeight + record.NaturalWhiteWeight +
                                       record.ArtificialWeight + record.RegularWeight + record.BlackWeight +
                                       record.RegularExtraWeight + record.BlackExtraWeight + record.WhiteExtraWeight +
                                       record.NaturalWhiteExtraWeight + record.OffCutsWeight + record.ReclaimedWeight +
                                       record.FluffWeight + record.LossWeight;

        decimal newCategorizedWeight = dto.RedWeight + dto.WhiteWeight +
                                       dto.NaturalWeight + dto.NaturalWhiteWeight +
                                       dto.ArtificialWeight + dto.RegularWeight + dto.BlackWeight +
                                       dto.RegularExtraWeight + dto.BlackExtraWeight + dto.WhiteExtraWeight +
                                       dto.NaturalWhiteExtraWeight + dto.OffCutsWeight + dto.ReclaimedWeight +
                                       dto.FluffWeight + dto.LossWeight;

        // Revert & re-apply weight deduction on the correct source
        if (record.WashGradingRecordId.HasValue)
        {
            var wgRecord = await _context.WashGradingRecords.FindAsync(record.WashGradingRecordId.Value);
            if (wgRecord != null)
            {
                wgRecord.RemainingWeight += oldCategorizedWeight; // restore old
                wgRecord.RemainingWeight -= newCategorizedWeight; // apply new
                if (Math.Abs(wgRecord.RemainingWeight) < 0.0001m) wgRecord.RemainingWeight = 0;
            }
        }
        else
        {
            decimal oldDeduction = isProductKg ? Math.Round(oldCategorizedWeight * 1.633m, 3) : oldCategorizedWeight;
            product.RemainingWeight += oldDeduction;
            decimal newDeduction = isProductKg ? Math.Round(newCategorizedWeight * 1.633m, 3) : newCategorizedWeight;
            product.RemainingWeight -= newDeduction;
        }

        record.Date = dto.Date;
        record.WorkerNames = dto.WorkerNames;
        record.Count = dto.Count;
        record.RemainingCount = dto.RemainingCount;
        record.UnitWeight = dto.UnitWeight;
        record.RedWeight = dto.RedWeight;
        record.RedCount = dto.RedCount;
        record.WhiteWeight = dto.WhiteWeight;
        record.WhiteCount = dto.WhiteCount;
        record.NaturalWeight = dto.NaturalWeight;
        record.NaturalCount = dto.NaturalCount;
        record.NaturalWhiteWeight = dto.NaturalWhiteWeight;
        record.NaturalWhiteCount = dto.NaturalWhiteCount;
        record.ArtificialWeight = dto.ArtificialWeight;
        record.ArtificialCount = dto.ArtificialCount;
        record.RegularWeight = dto.RegularWeight;
        record.RegularCount = dto.RegularCount;
        record.BlackWeight = dto.BlackWeight;
        record.BlackCount = dto.BlackCount;
        record.RegularExtraWeight = dto.RegularExtraWeight;
        record.RegularExtraCount = dto.RegularExtraCount;
        record.BlackExtraWeight = dto.BlackExtraWeight;
        record.BlackExtraCount = dto.BlackExtraCount;
        record.WhiteExtraWeight = dto.WhiteExtraWeight;
        record.WhiteExtraCount = dto.WhiteExtraCount;
        record.NaturalWhiteExtraWeight = dto.NaturalWhiteExtraWeight;
        record.NaturalWhiteExtraCount = dto.NaturalWhiteExtraCount;
        record.OffCutsWeight = dto.OffCutsWeight;
        record.OffCutsCount = dto.OffCutsCount;
        record.ReclaimedWeight = dto.ReclaimedWeight;
        record.ReclaimedCount = dto.ReclaimedCount;
        record.FluffWeight = dto.FluffWeight;
        record.FluffCount = dto.FluffCount;
        record.LossWeight = dto.LossWeight;
        record.TotalWeight = dto.TotalWeight;
        record.RemainingWeight = dto.RemainingWeight;
        record.RemainingWeightKg = dto.RemainingWeightKg;
        record.Difference = dto.Difference;
        record.WorkerFees = dto.WorkerFees;

        _context.ProcessingRecordWorkers.RemoveRange(record.Workers);
        record.Workers = dto.Workers.Select(w => new ProcessingRecordWorker
        {
            MessLabourWorkerId = w.MessLabourWorkerId,
            WorkerFee = w.WorkerFee
        }).ToList();

        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        var resultDto = new ProcessingRecordDto
        {
            Id = record.Id,
            Date = record.Date,
            ProductId = record.ProductId,
            ProductMarker = record.Product.Marker,
            WorkerNames = record.WorkerNames,
            Count = record.Count,
            RemainingCount = record.RemainingCount,
            UnitWeight = record.UnitWeight,
            RedWeight = record.RedWeight,
            RedCount = record.RedCount,
            WhiteWeight = record.WhiteWeight,
            WhiteCount = record.WhiteCount,
            NaturalWeight = record.NaturalWeight,
            NaturalCount = record.NaturalCount,
            NaturalWhiteWeight = record.NaturalWhiteWeight,
            NaturalWhiteCount = record.NaturalWhiteCount,
            ArtificialWeight = record.ArtificialWeight,
            ArtificialCount = record.ArtificialCount,
            RegularWeight = record.RegularWeight,
            RegularCount = record.RegularCount,
            BlackWeight = record.BlackWeight,
            BlackCount = record.BlackCount,
            RegularExtraWeight = record.RegularExtraWeight,
            RegularExtraCount = record.RegularExtraCount,
            BlackExtraWeight = record.BlackExtraWeight,
            BlackExtraCount = record.BlackExtraCount,
            WhiteExtraWeight = record.WhiteExtraWeight,
            WhiteExtraCount = record.WhiteExtraCount,
            NaturalWhiteExtraWeight = record.NaturalWhiteExtraWeight,
            NaturalWhiteExtraCount = record.NaturalWhiteExtraCount,
            OffCutsWeight = record.OffCutsWeight,
            OffCutsCount = record.OffCutsCount,
            ReclaimedWeight = record.ReclaimedWeight,
            ReclaimedCount = record.ReclaimedCount,
            FluffWeight = record.FluffWeight,
            FluffCount = record.FluffCount,
            LossWeight = record.LossWeight,
            TotalWeight = record.TotalWeight,
            RemainingWeight = record.RemainingWeight,
            RemainingWeightKg = record.RemainingWeightKg,
            Difference = record.Difference,
            WorkerFees = record.WorkerFees
        };

        return Ok(resultDto);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteRecord(int id)
    {
        var record = await _context.ProcessingRecords
            .Include(r => r.Product)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (record == null)
            return NotFound(new { message = "Record not found" });

        bool isLocked = await _context.PurificationProcesses.AnyAsync(p => p.ProcessingRecordId == id && p.DeleteFlg == 0) ||
                        await _context.PurifiedRecords.AnyAsync(pr => pr.ProcessingRecordId == id && pr.DeleteFlg == 0);

        if (isLocked)
            return BadRequest(new { message = "ဤမှတ်တမ်းကို purification တွင် အသုံးပြုထားသောကြောင့် ဖျက်၍မရပါ (Record is used in purification and cannot be deleted)" });

        decimal oldCategorizedWeight = record.RedWeight + record.WhiteWeight +
                                       record.NaturalWeight + record.NaturalWhiteWeight +
                                       record.ArtificialWeight + record.RegularWeight + record.BlackWeight +
                                       record.RegularExtraWeight + record.BlackExtraWeight + record.WhiteExtraWeight +
                                       record.NaturalWhiteExtraWeight + record.OffCutsWeight + record.ReclaimedWeight +
                                       record.FluffWeight + record.LossWeight;

        // Restore weight to the correct source
        if (record.WashGradingRecordId.HasValue)
        {
            var wgRecord = await _context.WashGradingRecords.FindAsync(record.WashGradingRecordId.Value);
            if (wgRecord != null)
            {
                wgRecord.RemainingWeight += oldCategorizedWeight;
                if (Math.Abs(wgRecord.RemainingWeight) < 0.0001m) wgRecord.RemainingWeight = 0;
            }
        }
        else
        {
            string productUnit = (record.Product.Unit ?? "").ToLower().Trim();
            bool isProductKg = productUnit.Contains("kg") || productUnit.Contains("kilogram");
            decimal restoreWeight = isProductKg ? Math.Round(oldCategorizedWeight * 1.633m, 3) : oldCategorizedWeight;
            record.Product.RemainingWeight += restoreWeight;
        }

        _context.ProcessingRecords.Remove(record);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        return NoContent();
    }
}

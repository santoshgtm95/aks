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
public class RefinementController : ControllerBase
{
    private readonly AKZDbContext _context;
    private readonly ChangeNotifierService _notifier;

    public RefinementController(AKZDbContext context, ChangeNotifierService notifier)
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

    // GET /api/refinement/available-categories
    // Returns PurifiedRecords that still have remaining stock (not yet used in Refinement)
    [HttpGet("available-categories")]
    public async Task<ActionResult<List<AvailablePurifiedCategoryDto>>> GetAvailableCategories()
    {
        var warehouseId = GetCurrentUserWarehouseId();

        var purifiedRecords = await _context.PurifiedRecords
            .Include(p => p.ProcessingRecord)
                .ThenInclude(r => r.Product)
                    .ThenInclude(pr => pr.Warehouse)
            .Where(p => p.DeleteFlg == 0)
            .Where(p => warehouseId == null || p.ProcessingRecord.Product.WarehouseId == warehouseId)
            .OrderByDescending(p => p.Date)
            .ToListAsync();

        // Fetch all refinement processes to calculate actual remaining
        var usedHistory = await _context.RefinementProcesses
            .Where(r => r.DeleteFlg == 0)
            .ToListAsync();

        var result = new List<AvailablePurifiedCategoryDto>();

        foreach (var p in purifiedRecords)
        {
            if (p.ProcessingRecord?.Product == null) continue;

            // Calculate how much of this PurifiedRecord has already been used in Refinement
            var used = usedHistory
                .Where(h => h.PurifiedRecordId == p.Id)
                .Sum(h => h.Count);

            double actualRemaining = p.RemainingCount - used;
            if (actualRemaining <= 0) continue;

            decimal unitWeight = (decimal)p.Count > 0 ? p.Weight / (decimal)p.Count : 0;
            decimal remainingWeight = (decimal)actualRemaining * unitWeight;

            string warehouseName = p.ProcessingRecord.Product.Warehouse?.Name ?? "";
            if (string.IsNullOrEmpty(warehouseName) && p.ProcessingRecord.Product.WarehouseId.HasValue)
            {
                var warehouse = await _context.Warehouses.FindAsync(p.ProcessingRecord.Product.WarehouseId.Value);
                if (warehouse != null) warehouseName = warehouse.Name;
            }

            result.Add(new AvailablePurifiedCategoryDto
            {
                PurifiedRecordId = p.Id,
                ProductMarker = p.ProcessingRecord.Product.Marker,
                WarehouseName = warehouseName,
                WarehouseId = p.ProcessingRecord.Product.WarehouseId,
                Category = p.Category,
                RemainingCount = actualRemaining,
                RemainingWeight = remainingWeight,
                UnitWeight = unitWeight
            });
        }

        return Ok(result);
    }

    // GET /api/refinement
    // Returns RefinementProcesses that still have unconsumed balance (for sidebar history tab)
    [HttpGet]
    public async Task<ActionResult<List<RefinementProcessDto>>> GetProcesses()
    {
        var warehouseId = GetCurrentUserWarehouseId();

        var processes = await _context.RefinementProcesses
            .Include(r => r.PurifiedRecord)
                .ThenInclude(p => p.ProcessingRecord)
                    .ThenInclude(pr => pr.Product)
                        .ThenInclude(prod => prod.Warehouse)
            .Include(r => r.Worker)
            .Include(r => r.RefiningProcesses)
            .Where(r => r.DeleteFlg == 0)
            .Where(r => warehouseId == null || r.PurifiedRecord.ProcessingRecord.Product.WarehouseId == warehouseId)
            .OrderByDescending(r => r.Date)
            .ToListAsync();

        var result = new List<RefinementProcessDto>();

        foreach (var r in processes)
        {
            decimal totalAssigned = r.Weight;
            decimal totalConsumed = r.RefiningProcesses
                .Where(rr => rr.DeleteFlg == 0)
                .Sum(rr => rr.Weight + rr.LostWeight + rr.SpoilageWeight + rr.ReturnWeight);

            decimal remainingWeight = totalAssigned - totalConsumed;
            if (remainingWeight <= 0.001m) continue;

            double usedCount = r.RefiningProcesses.Where(rr => rr.DeleteFlg == 0).Sum(rr => rr.Count);
            double remainingCount = r.Count - usedCount;

            string warehouseName = r.PurifiedRecord?.ProcessingRecord?.Product?.Warehouse?.Name ?? "";

            result.Add(new RefinementProcessDto
            {
                Id = r.Id,
                Date = r.Date,
                PurifiedRecordId = r.PurifiedRecordId,
                ProductMarker = r.PurifiedRecord?.ProcessingRecord?.Product?.Marker ?? "",
                Category = r.Category,
                Count = remainingCount,
                Weight = remainingWeight,
                OriginalCount = r.Count,
                OriginalWeight = r.Weight,
                RemainingCountAfter = r.RemainingCountAfter,
                RemainingWeightAfter = r.RemainingWeightAfter,
                WarehouseName = warehouseName,
                RefinementWorkerId = r.RefinementWorkerId,
                RefinementWorkerName = r.Worker?.Name ?? "",
                WorkerFees = r.WorkerFees,
            });
        }

        return Ok(result);
    }

    // GET /api/refinement/refining-processes
    // Returns all RefiningProcesses
    [HttpGet("refining-processes")]
    public async Task<ActionResult<List<RefiningProcessDto>>> GetRefiningProcesses()
    {
        var warehouseId = GetCurrentUserWarehouseId();

        var refiningProcesses = await _context.RefiningProcesses
            .Include(r => r.PurifiedRecord)
                .ThenInclude(p => p.ProcessingRecord)
                    .ThenInclude(pr => pr.Product)
                        .ThenInclude(prod => prod.Warehouse)
            .Include(r => r.Worker)
            .Include(r => r.RefinementProcess)
            .Include(r => r.RefinementRecords)
            .Where(r => r.DeleteFlg == 0)
            .Where(r => warehouseId == null || r.PurifiedRecord.ProcessingRecord.Product.WarehouseId == warehouseId)
            .OrderByDescending(r => r.Date)
            .ToListAsync();

        var result = new List<RefiningProcessDto>();

        foreach (var r in refiningProcesses)
        {
            decimal totalAssigned = r.Weight;
            decimal totalConsumed = r.RefinementRecords
                .Where(rr => rr.DeleteFlg == 0)
                .Sum(rr => rr.Weight + rr.LostWeight + rr.SpoilageWeight + rr.ReturnWeight + rr.DryWeight);

            decimal remainingWeight = Math.Max(0, totalAssigned - totalConsumed);

            double usedCount = r.RefinementRecords.Where(rr => rr.DeleteFlg == 0).Sum(rr => rr.Count);
            double remainingCount = Math.Max(0, r.Count - usedCount);

            string warehouseName = r.PurifiedRecord?.ProcessingRecord?.Product?.Warehouse?.Name ?? "";

            result.Add(new RefiningProcessDto
            {
                Id = r.Id,
                Date = r.Date,
                PurifiedRecordId = r.PurifiedRecordId,
                ProductMarker = r.PurifiedRecord?.ProcessingRecord?.Product?.Marker ?? "",
                WarehouseName = warehouseName,
                Category = r.Category,
                Count = remainingCount,
                Weight = remainingWeight,
                AssignedWeight = r.RefinementProcess?.Weight ?? r.Weight,
                RefinementWorkerId = r.RefinementWorkerId,
                RefinementWorkerName = r.Worker?.Name ?? "",
                LostWeight = r.LostWeight,
                SpoilageWeight = r.SpoilageWeight,
                ReturnWeight = r.ReturnWeight,
                IncreasedWeight = r.IncreasedWeight,
                RefinementProcessId = r.RefinementProcessId,
                RemainingCount = remainingCount,
                RemainingWeight = remainingWeight,
                WorkerFees = r.WorkerFees
            });
        }

        return Ok(result);
    }

    // GET /api/refinement/refinement-records
    // Returns all RefinementRecords (completed Refinement stock)
    [HttpGet("refinement-records")]
    public async Task<ActionResult<List<RefinementRecordDto>>> GetRefinementRecords()
    {
        var warehouseId = GetCurrentUserWarehouseId();

        var records = await _context.RefinementRecords
            .Include(r => r.PurifiedRecord)
                .ThenInclude(p => p.ProcessingRecord)
                    .ThenInclude(pr => pr.Product)
                        .ThenInclude(prod => prod.Warehouse)
            .Include(r => r.Worker)
            .Include(r => r.RefinementProcess)
            .Include(r => r.RefiningProcess)
                .ThenInclude(rp => rp.RefinementProcess)
            .Where(r => r.DeleteFlg == 0)
            .Where(r => warehouseId == null || r.PurifiedRecord.ProcessingRecord.Product.WarehouseId == warehouseId)
            .OrderByDescending(r => r.Date)
            .AsNoTracking()
            .ToListAsync();

        // One query instead of a synchronous query per record
        var lockedIds = (await _context.SingleDoubleDrawnRecords
            .Where(rr => rr.DeleteFlg == 0)
            .Select(rr => rr.RefinementRecordId)
            .ToListAsync()).ToHashSet();

        var result = new List<RefinementRecordDto>();

        foreach (var r in records)
        {
            if (r.PurifiedRecord?.ProcessingRecord?.Product == null) continue;

            string warehouseName = r.PurifiedRecord.ProcessingRecord.Product.Warehouse?.Name ?? "";
            if (string.IsNullOrEmpty(warehouseName) && r.PurifiedRecord.ProcessingRecord.Product.WarehouseId.HasValue)
            {
                var warehouse = await _context.Warehouses.FindAsync(r.PurifiedRecord.ProcessingRecord.Product.WarehouseId.Value);
                if (warehouse != null) warehouseName = warehouse.Name;
            }

            result.Add(new RefinementRecordDto
            {
                Id = r.Id,
                Date = r.Date,
                PurifiedRecordId = r.PurifiedRecordId,
                ProductMarker = r.PurifiedRecord.ProcessingRecord.Product.Marker,
                Category = r.Category,
                Count = r.Count,
                Weight = r.Weight,
                AssignedWeight = r.RefinementProcess?.Weight ?? r.RefiningProcess?.RefinementProcess?.Weight ?? r.Weight,
                WarehouseName = warehouseName,
                RefinementWorkerId = r.RefinementWorkerId,
                RefinementWorkerName = r.Worker?.Name ?? "",
                LostWeight = r.LostWeight,
                SpoilageWeight = r.SpoilageWeight,
                ReturnWeight = r.ReturnWeight,
                DryWeight = r.DryWeight,
                IncreasedWeight = r.IncreasedWeight,
                WorkerFees = r.WorkerFees,
                IsLocked = lockedIds.Contains(r.Id)
            });
        }

        return Ok(result);
    }


    // POST /api/refinement
    // Creates a RefinementProcess and decrements PurifiedRecord.RemainingCount
    [HttpPost]
    public async Task<ActionResult<RefinementProcessDto>> CreateProcess([FromBody] CreateRefinementProcessDto dto)
    {
        var purifiedRecord = await _context.PurifiedRecords
            .Include(p => p.ProcessingRecord)
                .ThenInclude(r => r.Product)
                    .ThenInclude(pr => pr.Warehouse)
            .FirstOrDefaultAsync(p => p.Id == dto.PurifiedRecordId);

        if (purifiedRecord == null) return BadRequest(new { message = "Purified record not found" });

        // Check remaining
        var usedSoFar = await _context.RefinementProcesses
            .Where(r => r.PurifiedRecordId == dto.PurifiedRecordId && r.DeleteFlg == 0)
            .SumAsync(r => r.Count);

        decimal unitWeight = (decimal)purifiedRecord.Count > 0 ? purifiedRecord.Weight / (decimal)purifiedRecord.Count : 0;
        double count = Math.Round(unitWeight > 0 ? (double)(dto.Weight / unitWeight) : dto.Count, 3);

        double actualRemaining = purifiedRecord.RemainingCount - usedSoFar;
        if (count > actualRemaining)
            return BadRequest(new { message = $"လက်ကျန် မလုံလောက်ပါ (ကျန်: {actualRemaining})" });

        double remCountAfter = actualRemaining - count;
        decimal remWeightAfter = (decimal)remCountAfter * unitWeight;

        var process = new RefinementProcess
        {
            Date = dto.Date.Date.Add(DateTime.UtcNow.AddHours(6.5).TimeOfDay),
            PurifiedRecordId = dto.PurifiedRecordId,
            Category = dto.Category,
            Count = count,
            Weight = dto.Weight,
            RemainingCountAfter = remCountAfter,
            RemainingWeightAfter = remWeightAfter,
            RefinementWorkerId = dto.RefinementWorkerId
        };

        _context.RefinementProcesses.Add(process);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        string warehouseName = purifiedRecord.ProcessingRecord?.Product?.Warehouse?.Name ?? "";

        return Ok(new RefinementProcessDto
        {
            Id = process.Id,
            Date = process.Date,
            PurifiedRecordId = process.PurifiedRecordId,
            ProductMarker = purifiedRecord.ProcessingRecord?.Product?.Marker ?? "",
            Category = process.Category,
            Count = process.Count,
            Weight = process.Weight,
            RemainingCountAfter = process.RemainingCountAfter,
            RemainingWeightAfter = process.RemainingWeightAfter,
            WarehouseName = warehouseName,
            RefinementWorkerId = process.RefinementWorkerId,
            RefinementWorkerName = ""
        });
    }

    // PUT /api/refinement/{id}
    // Creates or updates a RefiningProcess linked to the given process
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateProcess(int id, [FromBody] CreateRefinementProcessDto dto)
    {
        var process = await _context.RefinementProcesses
            .Include(r => r.PurifiedRecord)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (process == null) return NotFound();

        decimal unitWeight = (decimal)process.PurifiedRecord.Count > 0
            ? process.PurifiedRecord.Weight / (decimal)process.PurifiedRecord.Count
            : 0;
        double count = Math.Round(unitWeight > 0 ? (double)(dto.Weight / unitWeight) : dto.Count, 3);

        var refiningProcess = new RefiningProcess
        {
            Date = dto.Date.Date.Add(DateTime.UtcNow.AddHours(6.5).TimeOfDay),
            PurifiedRecordId = process.PurifiedRecordId,
            Category = process.Category,
            Count = count,
            Weight = dto.Weight,
            LostWeight = dto.LostWeight,
            SpoilageWeight = dto.SpoilageWeight,
            ReturnWeight = dto.ReturnWeight,
            IncreasedWeight = dto.IncreasedWeight,
            RemainingCount = count,
            RemainingWeight = dto.Weight,
            RefinementWorkerId = dto.RefinementWorkerId,
            RefinementProcessId = id,
            WorkerFees = dto.WorkerFees
        };
        _context.RefiningProcesses.Add(refiningProcess);

        process.WorkerFees = dto.WorkerFees;

        await _context.SaveChangesAsync();
        _notifier.NotifyChange();
        return Ok();
    }

    // DELETE /api/refinement/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProcess(int id)
    {
        var process = await _context.RefinementProcesses
            .Include(r => r.RefiningProcesses)
                .ThenInclude(rp => rp.RefinementRecords)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (process == null) return NotFound();

        // Remove linked RefiningProcesses and RefinementRecords
        foreach (var rp in process.RefiningProcesses.Where(r => r.DeleteFlg == 0))
        {
            foreach (var rec in rp.RefinementRecords.Where(r => r.DeleteFlg == 0))
            {
                _context.RefinementRecords.Remove(rec);
            }
            _context.RefiningProcesses.Remove(rp);
        }

        _context.RefinementProcesses.Remove(process);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();
        return NoContent();
    }

    // PUT /api/refinement/refining-processes/{id}
    // Creates a RefinementRecord linked to the given RefiningProcess
    [HttpPut("refining-processes/{id}")]
    public async Task<IActionResult> UpdateRefiningProcess(int id, [FromBody] CreateRefinementProcessDto dto)
    {
        var refiningProcess = await _context.RefiningProcesses
            .Include(r => r.PurifiedRecord)
            .Include(r => r.RefinementProcess)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (refiningProcess == null) return NotFound();

        decimal unitWeight = (decimal)refiningProcess.PurifiedRecord.Count > 0
            ? refiningProcess.PurifiedRecord.Weight / (decimal)refiningProcess.PurifiedRecord.Count
            : 0;
        double count = Math.Round(unitWeight > 0 ? (double)(dto.Weight / unitWeight) : dto.Count, 3);

        decimal assignedWeight = refiningProcess.RefinementProcess?.Weight ?? refiningProcess.Weight;
        decimal calculatedLostWeight = (assignedWeight > 0 && dto.Weight > 0)
            ? Math.Max(0, assignedWeight - (dto.Weight + refiningProcess.SpoilageWeight + refiningProcess.ReturnWeight))
            : dto.LostWeight;

        var refinementRecord = new RefinementRecord
        {
            Date = dto.Date.Date.Add(DateTime.UtcNow.AddHours(6.5).TimeOfDay),
            PurifiedRecordId = refiningProcess.PurifiedRecordId,
            Category = refiningProcess.Category,
            Count = count,
            Weight = dto.Weight,
            LostWeight = calculatedLostWeight,
            SpoilageWeight = refiningProcess.SpoilageWeight,
            ReturnWeight = refiningProcess.ReturnWeight,
            DryWeight = dto.DryWeight,
            IncreasedWeight = refiningProcess.IncreasedWeight,
            RemainingCount = count,
            RemainingWeight = dto.Weight,
            RefinementWorkerId = dto.RefinementWorkerId,
            RefinementProcessId = refiningProcess.RefinementProcessId,
            RefiningProcessId = id,
            WorkerFees = dto.WorkerFees
        };

        _context.RefinementRecords.Add(refinementRecord);

        await _context.SaveChangesAsync();
        _notifier.NotifyChange();
        return Ok();
    }

    // DELETE /api/refinement/refining-processes/{id}
    [HttpDelete("refining-processes/{id}")]
    public async Task<IActionResult> DeleteRefiningProcess(int id)
    {
        var refiningProcess = await _context.RefiningProcesses
            .Include(r => r.RefinementRecords)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (refiningProcess == null) return NotFound();

        // Remove linked RefinementRecords
        foreach (var rec in refiningProcess.RefinementRecords.Where(r => r.DeleteFlg == 0))
        {
            _context.RefinementRecords.Remove(rec);
        }

        _context.RefiningProcesses.Remove(refiningProcess);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();
        return NoContent();
    }

    // PUT /api/refinement/refinement-records/{id}
    [HttpPut("refinement-records/{id}")]
    public async Task<IActionResult> UpdateRefinementRecord(int id, [FromBody] CreateRefinementProcessDto dto)
    {
        var record = await _context.RefinementRecords
            .Include(r => r.PurifiedRecord)
            .Include(r => r.RefinementProcess)
            .Include(r => r.RefiningProcess)
                .ThenInclude(rp => rp.RefinementProcess)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (record == null) return NotFound();

        decimal unitWeight = (decimal)record.PurifiedRecord.Count > 0
            ? record.PurifiedRecord.Weight / (decimal)record.PurifiedRecord.Count
            : 0;
        double count = Math.Round(unitWeight > 0 ? (double)(dto.Weight / unitWeight) : dto.Count, 3);

        decimal assignedWeight = record.RefinementProcess?.Weight
            ?? record.RefiningProcess?.RefinementProcess?.Weight
            ?? record.Weight;

        decimal spoilage = record.SpoilageWeight;
        decimal ret = record.ReturnWeight;
        decimal calculatedLostWeight = (assignedWeight > 0 && dto.Weight > 0)
            ? Math.Max(0, assignedWeight - (dto.Weight + spoilage + ret))
            : dto.LostWeight;

        record.Date = dto.Date.Date.Add(DateTime.UtcNow.AddHours(6.5).TimeOfDay);
        record.Count = count;
        record.Weight = dto.Weight;
        record.LostWeight = calculatedLostWeight;
        record.SpoilageWeight = spoilage;
        record.ReturnWeight = ret;
        record.DryWeight = dto.DryWeight;
        record.IncreasedWeight = record.RefiningProcess?.IncreasedWeight ?? record.IncreasedWeight;
        record.RemainingCount = count;
        record.RemainingWeight = dto.Weight;
        record.RefinementWorkerId = dto.RefinementWorkerId;
        record.WorkerFees = dto.WorkerFees;


        // Sync process if exists
        if (record.RefinementProcessId.HasValue)
        {
            var process = await _context.RefinementProcesses.FindAsync(record.RefinementProcessId.Value);
            if (process != null)
            {
                process.Date = record.Date;
                process.Count = count;
                process.Weight = dto.Weight;
                process.RefinementWorkerId = dto.RefinementWorkerId;
                process.WorkerFees = dto.WorkerFees;
            }
        }

        await _context.SaveChangesAsync();
        _notifier.NotifyChange();
        return Ok();
    }

    // DELETE /api/refinement/refinement-records/{id}
    [HttpDelete("refinement-records/{id}")]
    public async Task<IActionResult> DeleteRefinementRecord(int id)
    {
        var record = await _context.RefinementRecords
            .FirstOrDefaultAsync(r => r.Id == id);

        if (record == null) return NotFound();


        _context.RefinementRecords.Remove(record);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();
        return NoContent();
    }
}

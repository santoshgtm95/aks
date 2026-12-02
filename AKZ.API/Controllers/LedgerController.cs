using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AKZ.API.Data;
using AKZ.API.DTOs;
using AKZ.API.Models;
using AKZ.API.Services;
using System.Globalization;

namespace AKZ.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class LedgerController : ControllerBase
{
    private readonly AKZDbContext _context;
    private readonly ChangeNotifierService _notifier;

    public LedgerController(AKZDbContext context, ChangeNotifierService notifier)
    {
        _context = context;
        _notifier = notifier;
    }

    [HttpGet]
    public async Task<ActionResult<List<LedgerDto>>> GetLedgers()
    {
        var ledgers = await _context.Ledgers
            .Include(l => l.Markers)
            .OrderByDescending(l => l.Date)
            .Select(l => new LedgerDto
            {
                Id = l.Id,
                LedgerName = l.LedgerName,
                Date = l.Date,
                Description = l.Description,
                Markers = l.Markers.Select(m => new LedgerMarkerDto
                {
                    ProductId = m.ProductId,
                    MarkerName = m.MarkerName
                }).ToList()
            })
            .ToListAsync();

        return Ok(ledgers);
    }

    [HttpPost]
    public async Task<ActionResult<LedgerDto>> CreateLedger([FromBody] CreateLedgerDto dto)
    {
        var ledger = new Ledger
        {
            LedgerName = dto.LedgerName,
            Date = dto.Date,
            Description = dto.Description
        };

        foreach (var markerDto in dto.Markers)
        {
            ledger.Markers.Add(new LedgerMarker
            {
                ProductId = markerDto.ProductId,
                MarkerName = markerDto.MarkerName
            });
        }

        _context.Ledgers.Add(ledger);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        return Ok(new LedgerDto
        {
            Id = ledger.Id,
            LedgerName = ledger.LedgerName,
            Date = ledger.Date,
            Description = ledger.Description,
            Markers = ledger.Markers.Select(m => new LedgerMarkerDto
            {
                ProductId = m.ProductId,
                MarkerName = m.MarkerName
            }).ToList()
        });
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteLedger(int id, [FromQuery] string? purchaseRecordIds = null)
    {
        var ledger = await _context.Ledgers
            .Include(l => l.Markers)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (ledger == null) return NotFound();

        if (await _context.Exports.AnyAsync(e => e.LedgerId == id))
        {
            return BadRequest(new { message = "Cannot delete a ledger that already has recorded export sales." });
        }

        var markerProductIds = ledger.Markers
            .Where(m => m.ProductId.HasValue)
            .Select(m => m.ProductId!.Value)
            .ToHashSet();

        var markerNames = ledger.Markers
            .Where(m => !string.IsNullOrWhiteSpace(m.MarkerName))
            .Select(m => m.MarkerName.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parsedPurchaseIds = (purchaseRecordIds ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.TryParse(s, out var pid) ? (int?)pid : null)
            .Where(pid => pid.HasValue)
            .Select(pid => pid!.Value)
            .ToHashSet();

        var parsedMarkerDates = markerNames
            .Select(name => DateTime.TryParse(name, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d1)
                ? d1.Date
                : DateTime.TryParse(name, CultureInfo.CurrentCulture, DateTimeStyles.None, out var d2)
                    ? d2.Date
                    : (DateTime?)null)
            .Where(d => d.HasValue)
            .Select(d => d!.Value)
            .ToHashSet();

        var candidateSemiExports = await _context.SemiExportRecords
            .Include(se => se.SingleDoubleDrawnRecord)
                .ThenInclude(sdd => sdd!.RefinementRecord)
                    .ThenInclude(rr => rr!.PurifiedRecord)
                        .ThenInclude(p => p!.ProcessingRecord)
                            .ThenInclude(pr => pr!.Product)
            .Include(se => se.SemiExportPurchaseRecord)
            .ToListAsync();

        var semiExportsToRemove = candidateSemiExports
            .Where(se =>
            {
                var product = se.SingleDoubleDrawnRecord?.RefinementRecord?.PurifiedRecord?.ProcessingRecord?.Product;
                if (product != null)
                {
                    if (markerProductIds.Contains(product.Id) || markerNames.Contains(product.Marker))
                    {
                        return true;
                    }
                }

                if (se.SemiExportPurchaseRecord != null)
                {
                    if (parsedPurchaseIds.Contains(se.SemiExportPurchaseRecord.Id))
                    {
                        return true;
                    }

                    if (parsedPurchaseIds.Count == 0 && parsedMarkerDates.Contains(se.SemiExportPurchaseRecord.CreatedAt.Date))
                    {
                        return true;
                    }
                }

                return false;
            })
            .ToList();

        if (semiExportsToRemove.Any())
        {
            _context.SemiExportRecords.RemoveRange(semiExportsToRemove);
        }

        if (ledger.Markers.Any())
        {
            _context.LedgerMarkers.RemoveRange(ledger.Markers);
        }

        _context.Ledgers.Remove(ledger);
        await _context.SaveChangesAsync();
        _notifier.NotifyChange();

        return NoContent();
    }
}

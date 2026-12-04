using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AKZ.API.Data;
using AKZ.API.DTOs;
using AKZ.API.Models;

namespace AKZ.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly AKZDbContext _context;

    public UsersController(AKZDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> GetUsers()
    {
        return Ok(await ToUserDtosAsync(_context.Users.Where(u => u.IsActive)));
    }

    // Flat queries + in-memory merge. The previous single query used a correlated
    // conditional subquery per user that SQL Server executed very slowly (~350ms for 9 users).
    // Rule kept: if a user has any UserPermission rows, use the granted ones; otherwise the role's.
    private async Task<List<UserDto>> ToUserDtosAsync(IQueryable<User> query)
    {
        var rows = await query.AsNoTracking()
            .Select(u => new
            {
                u.RoleId,
                Dto = new UserDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    FullName = u.FullName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    RoleName = u.Role.Name,
                    WarehouseId = u.WarehouseId,
                    WarehouseName = u.Warehouse != null ? u.Warehouse.Name : null
                }
            })
            .ToListAsync();

        var userIds = rows.Select(r => r.Dto.Id).ToList();
        var roleIds = rows.Select(r => r.RoleId).Distinct().ToList();

        var userPerms = (await _context.UserPermissions.AsNoTracking()
                .Where(up => userIds.Contains(up.UserId))
                .Select(up => new { up.UserId, up.IsGranted, up.Permission.Name })
                .ToListAsync())
            .ToLookup(up => up.UserId);

        var rolePerms = (await _context.RolePermissions.AsNoTracking()
                .Where(rp => roleIds.Contains(rp.RoleId))
                .Select(rp => new { rp.RoleId, rp.Permission.Name })
                .ToListAsync())
            .ToLookup(rp => rp.RoleId);

        foreach (var r in rows)
        {
            var own = userPerms[r.Dto.Id];
            r.Dto.Permissions = own.Any()
                ? own.Where(up => up.IsGranted).Select(up => up.Name).ToList()
                : rolePerms[r.RoleId].Select(rp => rp.Name).ToList();
        }

        return rows.Select(r => r.Dto).ToList();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> GetUser(int id)
    {
        var user = (await ToUserDtosAsync(_context.Users.Where(u => u.Id == id))).FirstOrDefault();

        if (user == null)
        {
            return NotFound();
        }

        return Ok(user);
    }

    [HttpPost]
    public async Task<ActionResult<UserDto>> CreateUser([FromBody] CreateUserDto dto)
    {
        // Check if username already exists
        if (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == dto.Username && u.DeleteFlg == 0))
        {
            return BadRequest(new { message = "Username already exists" });
        }

        // Check if email already exists
        if (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == dto.Email && u.DeleteFlg == 0))
        {
            return BadRequest(new { message = "Email already exists" });
        }

        // Validate RoleId
        if (dto.RoleId <= 0 || !await _context.Roles.AnyAsync(r => r.Id == dto.RoleId))
        {
            return BadRequest(new { message = "Please select a valid role" });
        }

        var user = new User
        {
            Username = dto.Username,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.Password),
            FullName = dto.FullName,
            Email = dto.Email,
            PhoneNumber = dto.PhoneNumber,
            RoleId = dto.RoleId,
            WarehouseId = dto.WarehouseId,
            IsActive = true
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        // Fetch combined permissions (Role + User Overrides)
        var userPermissions = await _context.UserPermissions
            .Where(up => up.UserId == user.Id)
            .Select(up => up.Permission.Name)
            .ToListAsync();

        var rolePermissions = await _context.RolePermissions
            .Where(rp => rp.RoleId == user.RoleId)
            .Select(rp => rp.Permission.Name)
            .ToListAsync();

        var effectivePermissions = userPermissions.Any() ? userPermissions : rolePermissions;

        var userDto = new UserDto
        {
            Id = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            RoleName = (await _context.Roles.FindAsync(user.RoleId))?.Name ?? "",
            Permissions = effectivePermissions
        };

        return CreatedAtAction(nameof(GetUser), new { id = user.Id }, userDto);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserDto dto)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound();
        }

        var targetRole = await _context.Roles.FindAsync(dto.RoleId);
        if (targetRole == null)
        {
            return BadRequest(new { message = "Please select a valid role" });
        }

        if (user.Role.Name == "Owner" && (targetRole.Name != "Owner" || !dto.IsActive))
        {
            var activeOwnerCount = await _context.Users
                .CountAsync(u => u.IsActive && u.Role.Name == "Owner");

            if (activeOwnerCount <= 1)
            {
                return BadRequest(new { message = "Cannot change role or deactivate the last Owner. There must be at least one Owner." });
            }
        }

        user.FullName = dto.FullName;
        user.Email = dto.Email;
        user.PhoneNumber = dto.PhoneNumber;
        user.RoleId = dto.RoleId;
        user.IsActive = dto.IsActive;
        user.WarehouseId = dto.WarehouseId;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
        {
            return NotFound();
        }

        if (user.Role.Name == "Owner")
        {
            var activeOwnerCount = await _context.Users
                .CountAsync(u => u.IsActive && u.Role.Name == "Owner");

            if (activeOwnerCount <= 1)
            {
                return BadRequest(new { message = "Cannot remove the last Owner. There must be at least one Owner." });
            }
        }

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpPost("{id}/change-password")]
    [Authorize(Roles = "Owner")]
    public async Task<IActionResult> ChangeStaffPassword(int id, [FromBody] ChangeStaffPasswordDto dto)
    {
        var currentUserIdStr = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(currentUserIdStr, out var currentUserId))
        {
            return Forbid();
        }

        var actingUser = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == currentUserId && u.IsActive);

        if (actingUser == null || actingUser.Role.Name != "Owner")
        {
            return Forbid();
        }

        var targetUser = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id && u.IsActive);

        if (targetUser == null)
        {
            return NotFound(new { message = "Staff member not found" });
        }

        if (string.IsNullOrWhiteSpace(dto.NewPassword))
        {
            return BadRequest(new { message = "New password is required" });
        }

        if (dto.NewPassword != dto.ConfirmNewPassword)
        {
            return BadRequest(new { message = "New password and confirm new password do not match" });
        }

        if (targetUser.Role.Name == "Owner")
        {
            if (string.IsNullOrWhiteSpace(dto.CurrentPassword) ||
                !BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, targetUser.PasswordHash))
            {
                return BadRequest(new { message = "Current password is incorrect" });
            }
        }
        else
        {
            if (string.IsNullOrWhiteSpace(dto.OwnerPassword) ||
                !BCrypt.Net.BCrypt.Verify(dto.OwnerPassword, actingUser.PasswordHash))
            {
                return BadRequest(new { message = "Owner password is incorrect" });
            }
        }

        targetUser.PasswordHash = BCrypt.Net.BCrypt.HashPassword(dto.NewPassword);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Password changed successfully" });
    }

    [HttpGet("{id}/permissions")]
    public async Task<ActionResult<List<int>>> GetUserPermissionIds(int id)
    {
        var permissionIds = await _context.UserPermissions
            .Where(up => up.UserId == id)
            .Select(up => up.PermissionId)
            .ToListAsync();

        // If no user-specific permissions, return role permissions as default
        if (!permissionIds.Any())
        {
            var user = await _context.Users
                .Include(u => u.Role)
                    .ThenInclude(r => r.RolePermissions)
                .FirstOrDefaultAsync(u => u.Id == id);
            
            if (user != null)
            {
                permissionIds = user.Role.RolePermissions.Select(rp => rp.PermissionId).ToList();
            }
        }

        return Ok(permissionIds);
    }

    [HttpPost("{id}/permissions")]
    public async Task<IActionResult> UpdateUserPermissions(int id, [FromBody] UpdateUserPermissionsDto dto)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null) return NotFound();

        // Remove existing user-specific permissions
        var existingPermissions = await _context.UserPermissions
            .Where(up => up.UserId == id)
            .ToListAsync();
        
        _context.UserPermissions.RemoveRange(existingPermissions);

        // Add new permissions
        foreach (var permId in dto.PermissionIds)
        {
            _context.UserPermissions.Add(new UserPermission
            {
                UserId = id,
                PermissionId = permId,
                IsGranted = true
            });
        }

        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("roles")]
    public async Task<ActionResult<List<Role>>> GetRoles()
    {
        var roles = await _context.Roles.ToListAsync();
        return Ok(roles);
    }
}

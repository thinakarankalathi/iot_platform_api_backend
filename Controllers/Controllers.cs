using System.Security.Claims;
using System.Text;
using System.Globalization;
using CsvHelper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using IotPlatform.Api.Data;
using IotPlatform.Api.DTOs;
using IotPlatform.Api.Models;
using IotPlatform.Api.Services;

namespace IotPlatform.Api.Controllers;

// ─── Auth ──────────────────────────────────────────────────────────────────
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    public AuthController(IAuthService auth) => _auth = auth;

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest req)
    {
        var result = await _auth.LoginAsync(req);
        if (result == null) return Unauthorized(new { message = "Invalid credentials" });
        return Ok(result);
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest req)
    {
        var result = await _auth.RegisterAsync(req);
        if (result == null) return Conflict(new { message = "Email already in use" });
        return Ok(result);
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest req)
    {
        await _auth.ForgotPasswordAsync(req.Email);
        return Ok(new { message = "If the email exists, a reset link has been sent." });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest req)
    {
        var ok = await _auth.ResetPasswordAsync(req.Token, req.NewPassword);
        if (!ok) return BadRequest(new { message = "Invalid or expired token" });
        return Ok(new { message = "Password reset successfully" });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var id = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _auth.GetUserByIdAsync(id);
        if (user == null) return NotFound();
        return Ok(user);
    }
}

// ─── Admin ─────────────────────────────────────────────────────────────────
[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _db;
    public AdminController(AppDbContext db) => _db = db;

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _db.Users
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Select(u => new UserDto(u.Id, u.Email, u.Username, u.IsActive,
                u.UserRoles.Select(ur => ur.Role.Name).ToList()))
            .ToListAsync();
        return Ok(users);
    }

    [HttpPost("assign-role")]
    public async Task<IActionResult> AssignRole([FromBody] AssignRoleRequest req)
    {
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == req.RoleName);
        if (role == null) return NotFound(new { message = "Role not found" });
        var exists = await _db.UserRoles.AnyAsync(ur => ur.UserId == req.UserId && ur.RoleId == role.Id);
        if (exists) return Conflict(new { message = "Role already assigned" });
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        _db.UserRoles.Add(new UserRole { UserId = req.UserId, RoleId = role.Id, AssignedBy = adminId });
        await _db.SaveChangesAsync();
        return Ok(new { message = "Role assigned" });
    }

    [HttpPost("revoke-role")]
    public async Task<IActionResult> RevokeRole([FromBody] RevokeRoleRequest req)
    {
        var role = await _db.Roles.FirstOrDefaultAsync(r => r.Name == req.RoleName);
        if (role == null) return NotFound(new { message = "Role not found" });
        var ur = await _db.UserRoles.FirstOrDefaultAsync(ur => ur.UserId == req.UserId && ur.RoleId == role.Id);
        if (ur == null) return NotFound(new { message = "Role not assigned" });
        _db.UserRoles.Remove(ur);
        await _db.SaveChangesAsync();
        return Ok(new { message = "Role revoked" });
    }

    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles() => Ok(await _db.Roles.ToListAsync());
}

// ─── Stations ──────────────────────────────────────────────────────────────
[ApiController]
[Route("api/stations")]
[Authorize]
public class StationsController : ControllerBase
{
    private readonly AppDbContext _db;
    public StationsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var stations = await _db.ClientStations
            .Include(s => s.Devices).ThenInclude(d => d.Parameters)
            .Include(s => s.Devices).ThenInclude(d => d.AuthKeys)
            .Select(s => new StationDto(s.Id, s.Name, s.Description, s.Location, s.IsActive,
                s.Devices.Select(d => new DeviceDto(d.Id, d.DeviceId, d.DeviceName, d.StationId, d.IsActive,
                    d.Parameters.Select(p => new ParameterDto(p.Id, p.ParameterId, p.ParameterName, p.Unit, p.DeviceId, p.IsActive)).ToList()
                )).ToList()
            )).ToListAsync();
        return Ok(stations);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var s = await _db.ClientStations
            .Include(s => s.Devices).ThenInclude(d => d.Parameters)
            .Include(s => s.Devices).ThenInclude(d => d.AuthKeys)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (s == null) return NotFound();
        return Ok(new StationDto(s.Id, s.Name, s.Description, s.Location, s.IsActive,
            s.Devices.Select(d => new DeviceDto(d.Id, d.DeviceId, d.DeviceName, d.StationId, d.IsActive,
                d.Parameters.Select(p => new ParameterDto(p.Id, p.ParameterId, p.ParameterName, p.Unit, p.DeviceId, p.IsActive)).ToList()
            )).ToList()));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateStationRequest req)
    {
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var station = new ClientStation { Name = req.Name, Description = req.Description, Location = req.Location, CreatedBy = adminId };
        _db.ClientStations.Add(station);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = station.Id }, station);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateStationRequest req)
    {
        var station = await _db.ClientStations.FindAsync(id);
        if (station == null) return NotFound();
        station.Name = req.Name; station.Description = req.Description;
        station.Location = req.Location; station.IsActive = req.IsActive;
        station.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(station);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var station = await _db.ClientStations.FindAsync(id);
        if (station == null) return NotFound();
        _db.ClientStations.Remove(station);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

// ─── Devices ───────────────────────────────────────────────────────────────
[ApiController]
[Route("api/devices")]
[Authorize]
public class DevicesController : ControllerBase
{
    private readonly AppDbContext _db;
    public DevicesController(AppDbContext db) => _db = db;

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateDeviceRequest req)
    {
        var device = new Device { DeviceId = req.DeviceId, DeviceName = req.DeviceName, StationId = req.StationId };
        _db.Devices.Add(device);
        await _db.SaveChangesAsync();
        return Ok(device);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDeviceRequest req)
    {
        var device = await _db.Devices.FindAsync(id);
        if (device == null) return NotFound();
        device.DeviceId = req.DeviceId; device.DeviceName = req.DeviceName;
        device.IsActive = req.IsActive; device.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(device);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var device = await _db.Devices.FindAsync(id);
        if (device == null) return NotFound();
        _db.Devices.Remove(device);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

// ─── Parameters ────────────────────────────────────────────────────────────
[ApiController]
[Route("api/parameters")]
[Authorize]
public class ParametersController : ControllerBase
{
    private readonly AppDbContext _db;
    public ParametersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var params_ = await _db.Parameters
            .Select(p => new ParameterDto(p.Id, p.ParameterId, p.ParameterName, p.Unit, p.DeviceId, p.IsActive))
            .ToListAsync();
        return Ok(params_);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create([FromBody] CreateParameterRequest req)
    {
        var param = new Parameter { ParameterId = req.ParameterId, ParameterName = req.ParameterName, Unit = req.Unit, DeviceId = req.DeviceId };
        _db.Parameters.Add(param);
        await _db.SaveChangesAsync();
        return Ok(param);
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var p = await _db.Parameters.FindAsync(id);
        if (p == null) return NotFound();
        _db.Parameters.Remove(p);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

// ─── Device Auth Keys ──────────────────────────────────────────────────────
[ApiController]
[Route("api/device-keys")]
[Authorize(Roles = "Admin")]
public class DeviceAuthKeysController : ControllerBase
{
    private readonly IDeviceAuthKeyService _keySvc;
    public DeviceAuthKeysController(IDeviceAuthKeyService keySvc) => _keySvc = keySvc;

    /// <summary>List all auth keys (no full key value – prefix only).</summary>
    [HttpGet]
    public async Task<IActionResult> GetAll()
        => Ok(await _keySvc.GetAllKeysAsync());

    /// <summary>List keys for a specific device.</summary>
    [HttpGet("device/{deviceDbId}")]
    public async Task<IActionResult> GetForDevice(Guid deviceDbId)
        => Ok(await _keySvc.GetKeysForDeviceAsync(deviceDbId));

    /// <summary>
    /// Generate a new API key for a device.
    /// The full key is returned ONCE in the response – it cannot be retrieved again.
    /// Any previously active key for the device is automatically revoked.
    /// </summary>
    [HttpPost("generate")]
    public async Task<IActionResult> Generate([FromBody] GenerateAuthKeyRequest req)
    {
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result  = await _keySvc.GenerateKeyAsync(req.DeviceDbId, req.Description, adminId);
        if (result == null) return NotFound(new { message = "Device not found." });
        return Ok(result);
    }

    /// <summary>Revoke (deactivate) a specific key.</summary>
    [HttpPost("{keyId}/revoke")]
    public async Task<IActionResult> Revoke(Guid keyId)
    {
        var adminId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var ok = await _keySvc.RevokeKeyAsync(keyId, adminId);
        if (!ok) return NotFound(new { message = "Key not found or already revoked." });
        return Ok(new { message = "Key revoked." });
    }
}

// ─── Data Ingestion API (Device-facing) ─────────────────────────────────────
[ApiController]
[Route("api/data")]
public class DataIngestionController : ControllerBase
{
    private readonly ISensorDataService _svc;
    public DataIngestionController(ISensorDataService svc) => _svc = svc;

    private DeviceAuthKey GetValidatedKey() =>
        (HttpContext.Items["ValidatedDeviceAuthKey"] as DeviceAuthKey)!;

    /// <summary>
    /// Ingest a single sensor reading.
    /// Requires X-Api-Key header (or ?apiKey= query param) with a valid device API key.
    /// Only parameters configured for the authenticated device are accepted.
    /// </summary>
    [HttpPost("ingest")]
    public async Task<IActionResult> Ingest([FromBody] IngestDataRequest req)
    {
        var key = GetValidatedKey();
        var (ok, err) = await _svc.IngestDataAsync(req, key);
        if (!ok) return BadRequest(new { message = err });
        return Ok(new { message = "Data recorded", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Ingest multiple sensor readings in one call.
    /// All items must belong to the authenticated device.
    /// </summary>
    [HttpPost("ingest/batch")]
    public async Task<IActionResult> IngestBatch([FromBody] List<IngestDataRequest> requests)
    {
        var key     = GetValidatedKey();
        var results = new List<object>();

        foreach (var req in requests)
        {
            var (ok, err) = await _svc.IngestDataAsync(req, key);
            results.Add(new { req.ParameterId, success = ok, error = err });
        }

        return Ok(results);
    }

    [Authorize]
    [HttpGet("live/{parameterId}")]
    public async Task<IActionResult> GetLive(Guid parameterId, [FromQuery] int lastN = 100)
    {
        var result = await _svc.GetLiveDataAsync(parameterId, lastN);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [Authorize]
    [HttpGet("historical/{parameterId}")]
    public async Task<IActionResult> GetHistorical(
        Guid parameterId, [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        var result = await _svc.GetHistoricalAsync(parameterId, from, to);
        if (result == null) return NotFound();
        return Ok(result);
    }
}

// ─── Reports ────────────────────────────────────────────────────────────────
[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly ISensorDataService _svc;
    public ReportsController(ISensorDataService svc) => _svc = svc;

    [HttpPost("csv")]
    public async Task<IActionResult> DownloadCsv([FromBody] ReportRequest req)
    {
        var data = await _svc.GetReportDataAsync(req);

        var ms     = new MemoryStream();
        var writer = new StreamWriter(ms, Encoding.UTF8);
        var csv    = new CsvWriter(writer, CultureInfo.InvariantCulture);

        csv.WriteField("Parameter"); csv.WriteField("Unit");
        csv.WriteField("Timestamp"); csv.WriteField("Value");
        await csv.NextRecordAsync();

        foreach (var paramData in data)
            foreach (var pt in paramData.Data)
            {
                csv.WriteField(paramData.ParameterName);
                csv.WriteField(paramData.Unit);
                csv.WriteField(pt.Timestamp.ToString("o"));
                csv.WriteField(pt.Value);
                await csv.NextRecordAsync();
            }

        await writer.FlushAsync();
        ms.Seek(0, SeekOrigin.Begin);
        return File(ms, "text/csv", $"report_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
    }
}

// ─── Dashboards ─────────────────────────────────────────────────────────────
[ApiController]
[Route("api/dashboards")]
[Authorize]
public class DashboardsController : ControllerBase
{
    private readonly AppDbContext _db;
    public DashboardsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> GetMyDashboards()
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var dashboards = await _db.Dashboards
            .Include(d => d.Widgets).ThenInclude(w => w.Parameter)
            .Where(d => d.UserId == userId)
            .ToListAsync();
        return Ok(dashboards.Select(MapDashboard));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateDashboardRequest req)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var dash = new Dashboard { UserId = userId, Name = req.Name };
        _db.Dashboards.Add(dash);
        await _db.SaveChangesAsync();
        return Ok(new DashboardDto(dash.Id, dash.Name, new()));
    }

    [HttpPost("{id}/widgets")]
    public async Task<IActionResult> AddWidget(Guid id, [FromBody] CreateWidgetRequest req)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var dash = await _db.Dashboards.FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);
        if (dash == null) return NotFound();
        var param = await _db.Parameters.FindAsync(req.ParameterId);
        if (param == null) return NotFound(new { message = "Parameter not found" });
        var widget = new DashboardWidget
        {
            DashboardId = id, ParameterId = req.ParameterId,
            Title = req.Title ?? param.ParameterName,
            PositionX = req.PositionX, PositionY = req.PositionY,
            Width = req.Width, Height = req.Height
        };
        _db.DashboardWidgets.Add(widget);
        await _db.SaveChangesAsync();
        return Ok(new WidgetDto(widget.Id, param.Id, param.ParameterName, param.Unit,
            widget.Title, widget.PositionX, widget.PositionY, widget.Width, widget.Height));
    }

    [HttpPut("{id}/widgets/{widgetId}")]
    public async Task<IActionResult> UpdateWidget(Guid id, Guid widgetId, [FromBody] UpdateWidgetRequest req)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var widget = await _db.DashboardWidgets
            .Include(w => w.Dashboard)
            .FirstOrDefaultAsync(w => w.Id == widgetId && w.Dashboard.UserId == userId);
        if (widget == null) return NotFound();
        widget.Title = req.Title; widget.PositionX = req.PositionX;
        widget.PositionY = req.PositionY; widget.Width = req.Width; widget.Height = req.Height;
        await _db.SaveChangesAsync();
        return Ok(widget);
    }

    [HttpDelete("{id}/widgets/{widgetId}")]
    public async Task<IActionResult> DeleteWidget(Guid id, Guid widgetId)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var widget = await _db.DashboardWidgets
            .Include(w => w.Dashboard)
            .FirstOrDefaultAsync(w => w.Id == widgetId && w.Dashboard.UserId == userId);
        if (widget == null) return NotFound();
        _db.DashboardWidgets.Remove(widget);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static DashboardDto MapDashboard(Dashboard d) =>
        new(d.Id, d.Name, d.Widgets.Select(w =>
            new WidgetDto(w.Id, w.ParameterId,
                w.Parameter?.ParameterName ?? "",
                w.Parameter?.Unit ?? "",
                w.Title, w.PositionX, w.PositionY, w.Width, w.Height)).ToList());
}

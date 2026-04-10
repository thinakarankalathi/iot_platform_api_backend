using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using IotPlatform.Api.Data;
using IotPlatform.Api.DTOs;
using IotPlatform.Api.Hubs;
using IotPlatform.Api.Models;

namespace IotPlatform.Api.Services;

public interface ISensorDataService
{
    Task<(bool Success, string? Error)> IngestDataAsync(
        IngestDataRequest request, DeviceAuthKey validatedKey);
    Task<SensorDataResponse?> GetLiveDataAsync(Guid parameterId, int lastN = 100);
    Task<SensorDataResponse?> GetHistoricalAsync(Guid parameterId, DateTime from, DateTime to);
    Task<List<SensorDataResponse>> GetReportDataAsync(ReportRequest request);
}

public class SensorDataService : ISensorDataService
{
    private readonly AppDbContext _db;
    private readonly IHubContext<SensorHub> _hub;

    public SensorDataService(AppDbContext db, IHubContext<SensorHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    public async Task<(bool Success, string? Error)> IngestDataAsync(
        IngestDataRequest request, DeviceAuthKey validatedKey)
    {
        var device = validatedKey.Device;

        // Security: parameter must belong to THIS device
        var parameter = await _db.Parameters
            .FirstOrDefaultAsync(p =>
                p.ParameterId == request.ParameterId &&
                p.DeviceId    == device.Id &&
                p.IsActive);

        if (parameter == null)
            return (false,
                $"Parameter '{request.ParameterId}' not found or not configured for device '{device.DeviceId}'.");

        if (!device.IsActive)
            return (false, "Device is disabled.");

        var data = new SensorData
        {
            ParameterId = parameter.Id,
            Value       = request.Value,
            Timestamp   = request.Timestamp ?? DateTime.UtcNow,
            ReceivedAt  = DateTime.UtcNow,
            DeviceId    = device.Id,
            StationId   = device.Station?.Id ?? device.StationId,
            AuthKeyId   = validatedKey.Id
        };

        _db.SensorData.Add(data);
        await _db.SaveChangesAsync();

        var payload = new
        {
            parameterId   = parameter.Id,
            parameterName = parameter.ParameterName,
            unit          = parameter.Unit,
            timestamp     = data.Timestamp,
            value         = data.Value
        };

        await _hub.Clients
            .Group($"param_{parameter.Id}")
            .SendAsync("NewDataPoint", payload);

        await _hub.Clients
            .Group($"station_{data.StationId}")
            .SendAsync("StationDataPoint", new
            {
                stationId   = data.StationId,
                deviceId    = device.Id,
                parameterId = parameter.Id,
                timestamp   = data.Timestamp,
                value       = data.Value
            });

        return (true, null);
    }

    public async Task<SensorDataResponse?> GetLiveDataAsync(Guid parameterId, int lastN = 100)
    {
        var param = await _db.Parameters.FindAsync(parameterId);
        if (param == null) return null;

        var data = await _db.SensorData
            .Where(s => s.ParameterId == parameterId)
            .OrderByDescending(s => s.Timestamp)
            .Take(lastN)
            .Select(s => new SensorDataPoint(s.Timestamp, s.Value))
            .ToListAsync();

        data.Reverse();
        return new SensorDataResponse(parameterId, param.ParameterName, param.Unit, data);
    }

    public async Task<SensorDataResponse?> GetHistoricalAsync(
        Guid parameterId, DateTime from, DateTime to)
    {
        var param = await _db.Parameters.FindAsync(parameterId);
        if (param == null) return null;

        var data = await _db.SensorData
            .Where(s => s.ParameterId == parameterId
                     && s.Timestamp >= from
                     && s.Timestamp <= to)
            .OrderBy(s => s.Timestamp)
            .Select(s => new SensorDataPoint(s.Timestamp, s.Value))
            .ToListAsync();

        return new SensorDataResponse(parameterId, param.ParameterName, param.Unit, data);
    }

    public async Task<List<SensorDataResponse>> GetReportDataAsync(ReportRequest request)
    {
        var query = _db.SensorData
            .Include(s => s.Parameter)
            .Where(s => s.Timestamp >= request.StartDate && s.Timestamp <= request.EndDate);

        if (request.StationIds.Any())
            query = query.Where(s => request.StationIds.Contains(s.StationId));

        if (request.DeviceIds.Any())
            query = query.Where(s => request.DeviceIds.Contains(s.DeviceId));

        var grouped = await query
            .GroupBy(s => new { s.ParameterId, s.Parameter.ParameterName, s.Parameter.Unit })
            .Select(g => new
            {
                g.Key.ParameterId,
                g.Key.ParameterName,
                g.Key.Unit,
                Points = g.OrderBy(s => s.Timestamp)
                          .Select(s => new SensorDataPoint(s.Timestamp, s.Value)).ToList()
            })
            .ToListAsync();

        return grouped
            .Select(g => new SensorDataResponse(
                g.ParameterId, g.ParameterName, g.Unit, g.Points))
            .ToList();
    }
}

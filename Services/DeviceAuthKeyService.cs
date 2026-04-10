using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using IotPlatform.Api.Data;
using IotPlatform.Api.DTOs;
using IotPlatform.Api.Models;

namespace IotPlatform.Api.Services;

public interface IDeviceAuthKeyService
{
    Task<DeviceAuthKeyCreatedDto?> GenerateKeyAsync(Guid deviceDbId, string? description, Guid createdBy);
    Task<bool> RevokeKeyAsync(Guid keyId, Guid revokedBy);
    Task<List<DeviceAuthKeyDto>> GetKeysForDeviceAsync(Guid deviceDbId);
    Task<List<DeviceAuthKeyDto>> GetAllKeysAsync();
    /// <summary>
    /// Validates the raw API key supplied by a device on the ingest path.
    /// Returns the DeviceAuthKey (with Device loaded) when valid, null otherwise.
    /// Also stamps LastUsedAt.
    /// </summary>
    Task<DeviceAuthKey?> ValidateKeyAsync(string rawApiKey);
}

public class DeviceAuthKeyService : IDeviceAuthKeyService
{
    private readonly AppDbContext _db;

    public DeviceAuthKeyService(AppDbContext db) => _db = db;

    // ── Generate ──────────────────────────────────────────────
    public async Task<DeviceAuthKeyCreatedDto?> GenerateKeyAsync(
        Guid deviceDbId, string? description, Guid createdBy)
    {
        var device = await _db.Devices
            .Include(d => d.Station)
            .FirstOrDefaultAsync(d => d.Id == deviceDbId);

        if (device == null) return null;

        // Deactivate any existing active keys for this device (1 active key policy)
        var existing = await _db.DeviceAuthKeys
            .Where(k => k.DeviceDbId == deviceDbId && k.IsActive)
            .ToListAsync();
        foreach (var old in existing)
        {
            old.IsActive = false;
            old.RevokedAt = DateTime.UtcNow;
            old.RevokedBy = createdBy;
        }

        // Generate cryptographically random 48-byte key → Base64URL → 64 chars
        var rawBytes = RandomNumberGenerator.GetBytes(48);
        var rawKey = Convert.ToBase64String(rawBytes)
            .Replace('+', '-').Replace('/', '_').Replace("=", "");

        // Prefix for UI identification (first 8 chars of key)
        var prefix = rawKey[..8];

        var entity = new DeviceAuthKey
        {
            DeviceDbId  = deviceDbId,
            ApiKey      = rawKey,
            KeyPrefix   = prefix,
            IsActive    = true,
            CreatedAt   = DateTime.UtcNow,
            CreatedBy   = createdBy,
            Description = description
        };

        _db.DeviceAuthKeys.Add(entity);
        await _db.SaveChangesAsync();

        return new DeviceAuthKeyCreatedDto(
            entity.Id,
            rawKey,                  // returned ONCE
            prefix,
            device.DeviceName,
            device.DeviceId,
            device.Station.Name,
            entity.CreatedAt,
            description
        );
    }

    // ── Revoke ────────────────────────────────────────────────
    public async Task<bool> RevokeKeyAsync(Guid keyId, Guid revokedBy)
    {
        var key = await _db.DeviceAuthKeys.FindAsync(keyId);
        if (key == null || !key.IsActive) return false;

        key.IsActive  = false;
        key.RevokedAt = DateTime.UtcNow;
        key.RevokedBy = revokedBy;
        await _db.SaveChangesAsync();
        return true;
    }

    // ── List for one device ───────────────────────────────────
    public async Task<List<DeviceAuthKeyDto>> GetKeysForDeviceAsync(Guid deviceDbId)
    {
        return await _db.DeviceAuthKeys
            .Include(k => k.Device).ThenInclude(d => d.Station)
            .Where(k => k.DeviceDbId == deviceDbId)
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => MapDto(k))
            .ToListAsync();
    }

    // ── List all keys (admin view) ────────────────────────────
    public async Task<List<DeviceAuthKeyDto>> GetAllKeysAsync()
    {
        return await _db.DeviceAuthKeys
            .Include(k => k.Device).ThenInclude(d => d.Station)
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => MapDto(k))
            .ToListAsync();
    }

    // ── Validate on ingest hot-path ───────────────────────────
    public async Task<DeviceAuthKey?> ValidateKeyAsync(string rawApiKey)
    {
        if (string.IsNullOrWhiteSpace(rawApiKey)) return null;

        var key = await _db.DeviceAuthKeys
            .Include(k => k.Device)
                .ThenInclude(d => d.Station)
            .Include(k => k.Device)
                .ThenInclude(d => d.Parameters)
            .FirstOrDefaultAsync(k => k.ApiKey == rawApiKey && k.IsActive);

        if (key == null) return null;

        // Stamp last-used (fire-and-forget style to avoid blocking ingest)
        key.LastUsedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return key;
    }

    // ── Mapper ────────────────────────────────────────────────
    private static DeviceAuthKeyDto MapDto(DeviceAuthKey k) =>
        new(k.Id, k.DeviceDbId,
            k.Device?.DeviceName ?? "",
            k.Device?.DeviceId   ?? "",
            k.Device?.Station?.Name ?? "",
            k.KeyPrefix, k.IsActive, k.CreatedAt,
            k.LastUsedAt, k.Description);
}

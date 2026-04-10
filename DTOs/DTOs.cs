namespace IotPlatform.Api.DTOs;

// Auth DTOs
public record LoginRequest(string Email, string Password);
public record RegisterRequest(string Email, string Username, string Password);
public record ForgotPasswordRequest(string Email);
public record ResetPasswordRequest(string Token, string NewPassword);
public record AuthResponse(string Token, string RefreshToken, UserDto User);

public record UserDto(Guid Id, string Email, string Username, bool IsActive, List<string> Roles);

// Admin DTOs
public record AssignRoleRequest(Guid UserId, string RoleName);
public record RevokeRoleRequest(Guid UserId, string RoleName);

// Configuration DTOs
public record CreateStationRequest(string Name, string? Description, string? Location);
public record UpdateStationRequest(string Name, string? Description, string? Location, bool IsActive);
public record StationDto(Guid Id, string Name, string? Description, string? Location, bool IsActive, List<DeviceDto> Devices);

public record CreateDeviceRequest(string DeviceId, string DeviceName, Guid StationId);
public record UpdateDeviceRequest(string DeviceId, string DeviceName, bool IsActive);
public record DeviceDto(Guid Id, string DeviceId, string DeviceName, Guid StationId, bool IsActive, List<ParameterDto> Parameters);

public record CreateParameterRequest(string ParameterId, string ParameterName, string Unit, Guid DeviceId);
public record UpdateParameterRequest(string ParameterName, string Unit, bool IsActive);
public record ParameterDto(Guid Id, string ParameterId, string ParameterName, string Unit, Guid DeviceId, bool IsActive);

// Sensor Data DTOs
public record IngestDataRequest(
    string DeviceId,
    string ParameterId,
    double Value,
    DateTime? Timestamp
);

public record SensorDataPoint(DateTime Timestamp, double Value);
public record SensorDataResponse(Guid ParameterId, string ParameterName, string Unit, List<SensorDataPoint> Data);

// Dashboard DTOs
public record CreateDashboardRequest(string Name);
public record DashboardDto(Guid Id, string Name, List<WidgetDto> Widgets);
public record CreateWidgetRequest(Guid DashboardId, Guid ParameterId, string? Title, int PositionX, int PositionY, int Width, int Height);
public record UpdateWidgetRequest(string? Title, int PositionX, int PositionY, int Width, int Height);
public record WidgetDto(Guid Id, Guid ParameterId, string ParameterName, string Unit, string? Title, int PositionX, int PositionY, int Width, int Height);

// Device Auth Key DTOs
public record GenerateAuthKeyRequest(Guid DeviceDbId, string? Description);
public record RevokeAuthKeyRequest(Guid KeyId);
public record DeviceAuthKeyDto(
    Guid Id,
    Guid DeviceDbId,
    string DeviceName,
    string DeviceStringId,
    string StationName,
    string KeyPrefix,           // first 8 chars only – full key never returned after creation
    bool IsActive,
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    string? Description
);
// Returned ONLY at creation time – contains the full key once
public record DeviceAuthKeyCreatedDto(
    Guid Id,
    string FullApiKey,          // shown once, not stored retrievably
    string KeyPrefix,
    string DeviceName,
    string DeviceStringId,
    string StationName,
    DateTime CreatedAt,
    string? Description
);

// Updated DeviceDto to include auth key summary
public record DeviceDtoV2(
    Guid Id,
    string DeviceId,
    string DeviceName,
    Guid StationId,
    bool IsActive,
    List<ParameterDto> Parameters,
    List<DeviceAuthKeyDto> AuthKeys
);
public record ReportRequest(
    DateTime StartDate,
    DateTime EndDate,
    List<Guid> StationIds,
    List<Guid> DeviceIds
);

// Historical Data
public record HistoricalDataRequest(Guid ParameterId, DateTime StartDate, DateTime EndDate);

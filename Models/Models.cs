using System.ComponentModel.DataAnnotations;

namespace IotPlatform.Api.Models;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public string Email { get; set; } = string.Empty;
    [Required] public string Username { get; set; } = string.Empty;
    [Required] public string PasswordHash { get; set; } = string.Empty;
    [Required] public string PasswordSalt { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? ResetToken { get; set; }
    public DateTime? ResetTokenExpiry { get; set; }
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

public class Role
{
    public int Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

public class UserRole
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public Guid? AssignedBy { get; set; }
}

public class ClientStation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Location { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public ICollection<Device> Devices { get; set; } = new List<Device>();
}

public class Device
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public string DeviceId { get; set; } = string.Empty;
    [Required] public string DeviceName { get; set; } = string.Empty;
    public Guid StationId { get; set; }
    public ClientStation Station { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<Parameter> Parameters { get; set; } = new List<Parameter>();
    public ICollection<DeviceAuthKey> AuthKeys { get; set; } = new List<DeviceAuthKey>();
}

public class DeviceAuthKey
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceDbId { get; set; }
    public Device Device { get; set; } = null!;
    [Required] public string ApiKey { get; set; } = string.Empty;
    [Required] public string KeyPrefix { get; set; } = string.Empty;   // first 8 chars, shown in UI
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Guid? CreatedBy { get; set; }
    public DateTime? RevokedAt { get; set; }
    public Guid? RevokedBy { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public string? Description { get; set; }
}

public class Parameter
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [Required] public string ParameterId { get; set; } = string.Empty;
    [Required] public string ParameterName { get; set; } = string.Empty;
    [Required] public string Unit { get; set; } = string.Empty;
    public Guid DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class SensorData
{
    public long Id { get; set; }
    public Guid ParameterId { get; set; }
    public Parameter Parameter { get; set; } = null!;
    public double Value { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public Guid DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public Guid StationId { get; set; }
    public ClientStation Station { get; set; } = null!;
    public Guid? AuthKeyId { get; set; }   // audit: which API key submitted this reading
}

public class Dashboard
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    [Required] public string Name { get; set; } = string.Empty;
    public string? LayoutJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<DashboardWidget> Widgets { get; set; } = new List<DashboardWidget>();
}

public class DashboardWidget
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DashboardId { get; set; }
    public Dashboard Dashboard { get; set; } = null!;
    public Guid ParameterId { get; set; }
    public Parameter Parameter { get; set; } = null!;
    public string WidgetType { get; set; } = "LineChart";
    public string? Title { get; set; }
    public int PositionX { get; set; }
    public int PositionY { get; set; }
    public int Width { get; set; } = 4;
    public int Height { get; set; } = 3;
    public string? ConfigJson { get; set; }
}

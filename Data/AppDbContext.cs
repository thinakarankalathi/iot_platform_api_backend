using Microsoft.EntityFrameworkCore;
using IotPlatform.Api.Models;

namespace IotPlatform.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<ClientStation> ClientStations => Set<ClientStation>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DeviceAuthKey> DeviceAuthKeys => Set<DeviceAuthKey>();
    public DbSet<Parameter> Parameters => Set<Parameter>();
    public DbSet<SensorData> SensorData => Set<SensorData>();
    public DbSet<Dashboard> Dashboards => Set<Dashboard>();
    public DbSet<DashboardWidget> DashboardWidgets => Set<DashboardWidget>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<UserRole>().HasKey(ur => new { ur.UserId, ur.RoleId });
        mb.Entity<UserRole>()
            .HasOne(ur => ur.User).WithMany(u => u.UserRoles).HasForeignKey(ur => ur.UserId);
        mb.Entity<UserRole>()
            .HasOne(ur => ur.Role).WithMany(r => r.UserRoles).HasForeignKey(ur => ur.RoleId);

        mb.Entity<Device>()
            .HasOne(d => d.Station).WithMany(s => s.Devices).HasForeignKey(d => d.StationId);

        mb.Entity<Parameter>()
            .HasOne(p => p.Device).WithMany(d => d.Parameters).HasForeignKey(p => p.DeviceId);

        // DeviceAuthKey
        mb.Entity<DeviceAuthKey>()
            .HasOne(k => k.Device).WithMany(d => d.AuthKeys).HasForeignKey(k => k.DeviceDbId);
        mb.Entity<DeviceAuthKey>()
            .HasIndex(k => new { k.ApiKey, k.IsActive });   // hot-path lookup
        mb.Entity<DeviceAuthKey>()
            .HasIndex(k => k.ApiKey).IsUnique();

        mb.Entity<SensorData>()
            .HasIndex(s => new { s.ParameterId, s.Timestamp });
        mb.Entity<SensorData>()
            .HasIndex(s => new { s.StationId, s.Timestamp });
        mb.Entity<SensorData>()
            .HasIndex(s => new { s.DeviceId, s.Timestamp });

        mb.Entity<Dashboard>()
            .HasOne(d => d.User).WithMany().HasForeignKey(d => d.UserId);
        mb.Entity<DashboardWidget>()
            .HasOne(w => w.Dashboard).WithMany(d => d.Widgets).HasForeignKey(w => w.DashboardId);

        mb.Entity<Role>().HasData(
            new Role { Id = 1, Name = "Admin", Description = "Full access" },
            new Role { Id = 2, Name = "Operator", Description = "View-only access" }
        );
    }
}

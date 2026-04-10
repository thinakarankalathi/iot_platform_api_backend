-- ============================================================
--  IoT Platform  –  Full Database Creation Script
--  Run this against a SQL Server instance (2019+)
--  Script is idempotent: safe to re-run (IF NOT EXISTS guards)
-- ============================================================

USE master;
GO

-- ── Create database if it does not exist ─────────────────────
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'IotPlatform')
BEGIN
    CREATE DATABASE IotPlatform;
    PRINT 'Database IotPlatform created.';
END
ELSE
    PRINT 'Database IotPlatform already exists – skipping creation.';
GO

USE IotPlatform;
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: Roles
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Roles')
BEGIN
    CREATE TABLE Roles (
        Id          INT           NOT NULL IDENTITY(1,1),
        Name        NVARCHAR(50)  NOT NULL,
        Description NVARCHAR(200)     NULL,

        CONSTRAINT PK_Roles       PRIMARY KEY (Id),
        CONSTRAINT UQ_Roles_Name  UNIQUE      (Name)
    );

    -- Seed built-in roles
    INSERT INTO Roles (Name, Description) VALUES
        ('Admin',    'Full access to all platform features'),
        ('Operator', 'View-only access to data and dashboards');

    PRINT 'Table Roles created and seeded.';
END
ELSE
    PRINT 'Table Roles already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: Users
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Users')
BEGIN
    CREATE TABLE Users (
        Id                UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        Email             NVARCHAR(256)    NOT NULL,
        Username          NVARCHAR(100)    NOT NULL,
        PasswordHash      NVARCHAR(512)    NOT NULL,
        PasswordSalt      NVARCHAR(256)    NOT NULL,
        IsActive          BIT              NOT NULL DEFAULT 1,
        CreatedAt         DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt         DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        ResetToken        NVARCHAR(512)        NULL,
        ResetTokenExpiry  DATETIME2            NULL,

        CONSTRAINT PK_Users         PRIMARY KEY (Id),
        CONSTRAINT UQ_Users_Email   UNIQUE      (Email),
        CONSTRAINT UQ_Users_Name    UNIQUE      (Username)
    );

    PRINT 'Table Users created.';
END
ELSE
    PRINT 'Table Users already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: UserRoles
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'UserRoles')
BEGIN
    CREATE TABLE UserRoles (
        UserId      UNIQUEIDENTIFIER NOT NULL,
        RoleId      INT              NOT NULL,
        AssignedAt  DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        AssignedBy  UNIQUEIDENTIFIER     NULL,

        CONSTRAINT PK_UserRoles          PRIMARY KEY (UserId, RoleId),
        CONSTRAINT FK_UserRoles_Users    FOREIGN KEY (UserId)     REFERENCES Users(Id) ON DELETE CASCADE,
        CONSTRAINT FK_UserRoles_Roles    FOREIGN KEY (RoleId)     REFERENCES Roles(Id) ON DELETE CASCADE,
        CONSTRAINT FK_UserRoles_AssignBy FOREIGN KEY (AssignedBy) REFERENCES Users(Id)
    );

    PRINT 'Table UserRoles created.';
END
ELSE
    PRINT 'Table UserRoles already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: ClientStations
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'ClientStations')
BEGIN
    CREATE TABLE ClientStations (
        Id          UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        Name        NVARCHAR(200)    NOT NULL,
        Description NVARCHAR(500)        NULL,
        Location    NVARCHAR(200)        NULL,
        IsActive    BIT              NOT NULL DEFAULT 1,
        CreatedAt   DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt   DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy   UNIQUEIDENTIFIER     NULL,

        CONSTRAINT PK_ClientStations       PRIMARY KEY (Id),
        CONSTRAINT FK_Stations_CreatedBy   FOREIGN KEY (CreatedBy) REFERENCES Users(Id)
    );

    PRINT 'Table ClientStations created.';
END
ELSE
    PRINT 'Table ClientStations already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: Devices
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Devices')
BEGIN
    CREATE TABLE Devices (
        Id          UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        DeviceId    NVARCHAR(100)    NOT NULL,   -- Human-readable identifier (keyed on device)
        DeviceName  NVARCHAR(200)    NOT NULL,
        StationId   UNIQUEIDENTIFIER NOT NULL,
        IsActive    BIT              NOT NULL DEFAULT 1,
        CreatedAt   DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt   DATETIME2        NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT PK_Devices              PRIMARY KEY (Id),
        CONSTRAINT UQ_Devices_Id_Station   UNIQUE (DeviceId, StationId),
        CONSTRAINT FK_Devices_Station      FOREIGN KEY (StationId) REFERENCES ClientStations(Id) ON DELETE CASCADE
    );

    PRINT 'Table Devices created.';
END
ELSE
    PRINT 'Table Devices already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: DeviceAuthKeys
--  One device can have multiple keys (rotation support).
--  Only one key is Active at a time (enforced by app logic).
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'DeviceAuthKeys')
BEGIN
    CREATE TABLE DeviceAuthKeys (
        Id           UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        DeviceDbId   UNIQUEIDENTIFIER NOT NULL,             -- FK → Devices.Id
        ApiKey       NVARCHAR(128)    NOT NULL,             -- cryptographically random, stored as plain (or hashed)
        KeyPrefix    NVARCHAR(12)     NOT NULL,             -- first 8 chars shown in UI for identification
        IsActive     BIT              NOT NULL DEFAULT 1,
        CreatedAt    DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        CreatedBy    UNIQUEIDENTIFIER     NULL,
        RevokedAt    DATETIME2            NULL,
        RevokedBy    UNIQUEIDENTIFIER     NULL,
        LastUsedAt   DATETIME2            NULL,
        Description  NVARCHAR(200)        NULL,             -- optional label ("factory key", "replaced 2024-05" …)

        CONSTRAINT PK_DeviceAuthKeys        PRIMARY KEY (Id),
        CONSTRAINT UQ_DeviceAuthKeys_Key    UNIQUE      (ApiKey),
        CONSTRAINT FK_AuthKeys_Device       FOREIGN KEY (DeviceDbId) REFERENCES Devices(Id)  ON DELETE CASCADE,
        CONSTRAINT FK_AuthKeys_CreatedBy    FOREIGN KEY (CreatedBy)  REFERENCES Users(Id),
        CONSTRAINT FK_AuthKeys_RevokedBy    FOREIGN KEY (RevokedBy)  REFERENCES Users(Id)
    );

    -- Fast lookup index for ingest hot-path
    CREATE INDEX IX_DeviceAuthKeys_ApiKey_Active
        ON DeviceAuthKeys (ApiKey, IsActive)
        INCLUDE (DeviceDbId, LastUsedAt);

    PRINT 'Table DeviceAuthKeys created.';
END
ELSE
    PRINT 'Table DeviceAuthKeys already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: Parameters
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Parameters')
BEGIN
    CREATE TABLE Parameters (
        Id            UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        ParameterId   NVARCHAR(100)    NOT NULL,   -- Human-readable identifier
        ParameterName NVARCHAR(200)    NOT NULL,
        Unit          NVARCHAR(50)     NOT NULL,
        DeviceId      UNIQUEIDENTIFIER NOT NULL,
        IsActive      BIT              NOT NULL DEFAULT 1,
        CreatedAt     DATETIME2        NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT PK_Parameters            PRIMARY KEY (Id),
        CONSTRAINT UQ_Parameters_Id_Device  UNIQUE (ParameterId, DeviceId),
        CONSTRAINT FK_Parameters_Device     FOREIGN KEY (DeviceId) REFERENCES Devices(Id) ON DELETE CASCADE
    );

    PRINT 'Table Parameters created.';
END
ELSE
    PRINT 'Table Parameters already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: SensorData  (time-series, append-only)
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'SensorData')
BEGIN
    CREATE TABLE SensorData (
        Id          BIGINT           NOT NULL IDENTITY(1,1),
        ParameterId UNIQUEIDENTIFIER NOT NULL,
        DeviceId    UNIQUEIDENTIFIER NOT NULL,
        StationId   UNIQUEIDENTIFIER NOT NULL,
        Value       FLOAT            NOT NULL,
        Timestamp   DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        ReceivedAt  DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        AuthKeyId   UNIQUEIDENTIFIER     NULL,   -- which key was used (audit trail)

        CONSTRAINT PK_SensorData        PRIMARY KEY (Id),
        CONSTRAINT FK_SD_Parameter      FOREIGN KEY (ParameterId) REFERENCES Parameters(Id),
        CONSTRAINT FK_SD_Device         FOREIGN KEY (DeviceId)    REFERENCES Devices(Id),
        CONSTRAINT FK_SD_Station        FOREIGN KEY (StationId)   REFERENCES ClientStations(Id),
        CONSTRAINT FK_SD_AuthKey        FOREIGN KEY (AuthKeyId)   REFERENCES DeviceAuthKeys(Id)
    );

    -- Primary query patterns
    CREATE INDEX IX_SensorData_Param_Time
        ON SensorData (ParameterId, Timestamp DESC)
        INCLUDE (Value);

    CREATE INDEX IX_SensorData_Station_Time
        ON SensorData (StationId, Timestamp DESC)
        INCLUDE (DeviceId, ParameterId, Value);

    CREATE INDEX IX_SensorData_Device_Time
        ON SensorData (DeviceId, Timestamp DESC)
        INCLUDE (ParameterId, Value);

    PRINT 'Table SensorData created with indexes.';
END
ELSE
    PRINT 'Table SensorData already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: Dashboards
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Dashboards')
BEGIN
    CREATE TABLE Dashboards (
        Id         UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        UserId     UNIQUEIDENTIFIER NOT NULL,
        Name       NVARCHAR(200)    NOT NULL,
        LayoutJson NVARCHAR(MAX)        NULL,
        CreatedAt  DATETIME2        NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt  DATETIME2        NOT NULL DEFAULT GETUTCDATE(),

        CONSTRAINT PK_Dashboards      PRIMARY KEY (Id),
        CONSTRAINT FK_Dash_User       FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
    );

    PRINT 'Table Dashboards created.';
END
ELSE
    PRINT 'Table Dashboards already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  TABLE: DashboardWidgets
-- ════════════════════════════════════════════════════════════
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'DashboardWidgets')
BEGIN
    CREATE TABLE DashboardWidgets (
        Id           UNIQUEIDENTIFIER NOT NULL DEFAULT NEWID(),
        DashboardId  UNIQUEIDENTIFIER NOT NULL,
        ParameterId  UNIQUEIDENTIFIER NOT NULL,
        WidgetType   NVARCHAR(50)     NOT NULL DEFAULT 'LineChart',
        Title        NVARCHAR(200)        NULL,
        PositionX    INT              NOT NULL DEFAULT 0,
        PositionY    INT              NOT NULL DEFAULT 0,
        Width        INT              NOT NULL DEFAULT 4,
        Height       INT              NOT NULL DEFAULT 3,
        ConfigJson   NVARCHAR(MAX)        NULL,

        CONSTRAINT PK_DashboardWidgets      PRIMARY KEY (Id),
        CONSTRAINT FK_Widget_Dashboard      FOREIGN KEY (DashboardId) REFERENCES Dashboards(Id)  ON DELETE CASCADE,
        CONSTRAINT FK_Widget_Parameter      FOREIGN KEY (ParameterId) REFERENCES Parameters(Id)
    );

    PRINT 'Table DashboardWidgets created.';
END
ELSE
    PRINT 'Table DashboardWidgets already exists – skipping.';
GO

-- ════════════════════════════════════════════════════════════
--  VIEWS  (convenience queries used by reporting)
-- ════════════════════════════════════════════════════════════

-- v_LatestSensorData – most-recent value per parameter
IF OBJECT_ID('dbo.v_LatestSensorData', 'V') IS NOT NULL
    DROP VIEW dbo.v_LatestSensorData;
GO
CREATE VIEW dbo.v_LatestSensorData AS
SELECT
    sd.ParameterId,
    p.ParameterName,
    p.Unit,
    sd.DeviceId,
    d.DeviceName,
    d.DeviceId   AS DeviceStringId,
    sd.StationId,
    cs.Name      AS StationName,
    sd.Value,
    sd.Timestamp
FROM SensorData sd
INNER JOIN (
    SELECT ParameterId, MAX(Timestamp) AS MaxTs
    FROM SensorData
    GROUP BY ParameterId
) latest ON sd.ParameterId = latest.ParameterId AND sd.Timestamp = latest.MaxTs
INNER JOIN Parameters    p  ON p.Id  = sd.ParameterId
INNER JOIN Devices       d  ON d.Id  = sd.DeviceId
INNER JOIN ClientStations cs ON cs.Id = sd.StationId;
GO

-- v_DeviceAuthSummary – active key info per device (no key value exposed)
IF OBJECT_ID('dbo.v_DeviceAuthSummary', 'V') IS NOT NULL
    DROP VIEW dbo.v_DeviceAuthSummary;
GO
CREATE VIEW dbo.v_DeviceAuthSummary AS
SELECT
    d.Id           AS DeviceDbId,
    d.DeviceId     AS DeviceStringId,
    d.DeviceName,
    cs.Id          AS StationId,
    cs.Name        AS StationName,
    k.Id           AS KeyId,
    k.KeyPrefix,
    k.CreatedAt    AS KeyCreatedAt,
    k.LastUsedAt,
    k.Description  AS KeyDescription,
    k.IsActive     AS KeyIsActive
FROM Devices d
INNER JOIN ClientStations cs ON cs.Id = d.StationId
LEFT  JOIN DeviceAuthKeys k  ON k.DeviceDbId = d.Id AND k.IsActive = 1;
GO

PRINT '============================================================';
PRINT ' IoT Platform database setup complete.';
PRINT ' Tables : Users, Roles, UserRoles, ClientStations, Devices,';
PRINT '          DeviceAuthKeys, Parameters, SensorData,';
PRINT '          Dashboards, DashboardWidgets';
PRINT ' Views  : v_LatestSensorData, v_DeviceAuthSummary';
PRINT '============================================================';
GO

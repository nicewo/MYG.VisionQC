using System.Text.Json.Serialization;
using MYG.VisionQC.Core.Storage;

namespace MYG.VisionQC.Core.Models;

public enum CameraMode
{
    Real,
    Demo
}

/// <summary>Operator-cycle timing in milliseconds (SPEC S3).</summary>
public class DelaySettings
{
    public int PreScanMs { get; set; } = 300;
    public int CaptureSettleMs { get; set; } = 120;
    public int ScanStepMs { get; set; } = 20;
    public int ResultMs { get; set; } = 50;
    public int OkBeforeStampMs { get; set; } = 200;
    public int StampHoldMs { get; set; } = 500;
    public int AfterStampMs { get; set; } = 300;
    public int NokHoldMs { get; set; } = 1500;
    public int ExternalQrTimeoutS { get; set; } = 10;
}

/// <summary>Serial output (one byte, bit i = output i).</summary>
public class UartSettings
{
    public bool Enabled { get; set; }
    public string Port { get; set; } = "COM1";
    public int Baud { get; set; } = 9600;
    public int LampBit { get; set; } = 0;
    public int PistonBit { get; set; } = 1;
    public int StampBit { get; set; } = 2;
    public int AuxBit { get; set; } = 3;
}

/// <summary>Siemens S7 link via Sharp7.</summary>
public class PlcSettings
{
    public bool Enabled { get; set; }
    public string Ip { get; set; } = "127.0.0.1";
    public int Rack { get; set; } = 0;
    public int Slot { get; set; } = 1;
    public int Db { get; set; } = 1;
    public int OutByte { get; set; } = 0;
    public int LampBit { get; set; } = 0;
    public int PistonBit { get; set; } = 1;
    public int StampBit { get; set; } = 2;
    public int AuxBit { get; set; } = 3;
    public int InByte { get; set; } = 0;
    public int StartBit { get; set; } = 0;
    public int ResetBit { get; set; } = 1;
}

/// <summary>Operator screen footer texts; empty values are not shown.</summary>
public class BrandingSettings
{
    public string Email { get; set; } = string.Empty;
    public string Website { get; set; } = string.Empty;
}

/// <summary>Application settings stored as settings.json (SPEC S3).</summary>
public class AppSettings
{
    public DelaySettings Delays { get; set; } = new();
    public UartSettings Uart { get; set; } = new();
    public PlcSettings Plc { get; set; } = new();
    public BrandingSettings Branding { get; set; } = new();

    /// <summary>
    /// SHA256 hex of the admin password. Empty (default) = no password: Settings opens directly.
    /// The password is optional because on many lines the operator does everything.
    /// </summary>
    public string AdminPasswordHash { get; set; } = string.Empty;

    [JsonIgnore]
    public bool HasAdminPassword => !string.IsNullOrWhiteSpace(AdminPasswordHash);

    /// <summary>"tr" or "en".</summary>
    public string Language { get; set; } = "tr";

    public string ActiveRecipe { get; set; } = "Demo";
    public CameraMode CameraMode { get; set; } = CameraMode.Demo;
}

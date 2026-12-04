using System;

namespace STNG.ChildDevices;

public class ChildDeviceOptions
{
    public const string Section = "ChildDevices";
    public const string ClientId = "STNG_Child_Mobile";
    public const int PairedDeviceLimit = 3;
    public TimeSpan PairingLifetime { get; set; } = TimeSpan.FromMinutes(5);
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromMinutes(10);
    public TimeSpan InactivityLifetime { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan MaximumSessionLifetime { get; set; } = TimeSpan.FromDays(30);
}

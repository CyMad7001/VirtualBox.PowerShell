using System;

namespace VirtualBox.Runtime;

/// <summary>Release-neutral snapshot of a device attached to a VirtualBox storage controller.</summary>
public sealed class VirtualBoxMediumAttachment
{
    internal VirtualBoxMediumAttachment(string controller, int port, int device, string deviceType, bool passthrough, string? mediumId, string? mediumLocation, string? mediumName, string? mediumFormat, string? mediumState, string? mediumType)
    {
        Controller = controller;
        Port = port;
        Device = device;
        DeviceType = deviceType;
        Passthrough = passthrough;
        MediumId = mediumId;
        MediumLocation = mediumLocation;
        MediumName = mediumName;
        MediumFormat = mediumFormat;
        MediumState = mediumState;
        MediumType = mediumType;
    }

    public string Controller { get; }
    public int Port { get; }
    public int Device { get; }
    public string DeviceType { get; }
    public bool Passthrough { get; }
    public string? MediumId { get; }
    public string? MediumLocation { get; }
    public string? MediumName { get; }
    public string? MediumFormat { get; }
    public string? MediumState { get; }
    public string? MediumType { get; }
}

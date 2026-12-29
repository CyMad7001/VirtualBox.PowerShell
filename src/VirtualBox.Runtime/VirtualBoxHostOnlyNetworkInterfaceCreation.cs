using System;

namespace VirtualBox.Runtime;

/// <summary>Represents a host-only network interface creation operation.</summary>
public sealed class VirtualBoxHostOnlyNetworkInterfaceCreation : IDisposable
{
    public VirtualBoxHostOnlyNetworkInterfaceCreation(string interfaceId, VirtualBoxProgress progress)
    {
        InterfaceId = string.IsNullOrWhiteSpace(interfaceId) ? throw new ArgumentException("An interface identifier is required.", nameof(interfaceId)) : interfaceId;
        Progress = progress ?? throw new ArgumentNullException(nameof(progress));
    }

    /// <summary>Stable identifier of the newly created host-only interface.</summary>
    public string InterfaceId { get; }

    /// <summary>Asynchronous creation progress. Dispose this result to wait for completion and release progress.</summary>
    public VirtualBoxProgress Progress { get; }

    public void Dispose() => Progress.Dispose();
}

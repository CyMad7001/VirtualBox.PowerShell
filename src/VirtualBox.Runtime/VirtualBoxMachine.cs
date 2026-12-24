using System;
using System.Collections.Generic;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine : IDisposable
{
    private IVirtualBoxMachineAdapter? _adapter;

    internal VirtualBoxMachine(IVirtualBoxMachineAdapter adapter) =>
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));

    /// <summary>Gets the raw VirtualBox 7.2 machine interface.</summary>
    public IMachine Raw => RawObject as IMachine
        ?? throw new NotSupportedException("The Raw property exposes only the VirtualBox 7.2 machine interface. Use RawObject for other release families.");

    /// <summary>Gets the release-specific raw machine COM interface.</summary>
    public object RawObject => Adapter.RawObject;

    public string Name => Adapter.Name;
    public string Id => Adapter.Id;
    public string Description => Adapter.Description;
    public string OSTypeId => Adapter.OSTypeId;
    public MachineState State => Adapter.State;
    public uint CPUCount => Adapter.CPUCount;
    public uint MemorySize => Adapter.MemorySize;
    public string SettingsFilePath => Adapter.SettingsFilePath;
    public string SnapshotFolder => Adapter.SnapshotFolder;
    public uint CPUExecutionCap => Adapter.CPUExecutionCap;

    /// <summary>Gets a release-neutral snapshot of common machine configuration and lifecycle metadata.</summary>
    public VirtualBoxMachineConfiguration GetConfigurationInfo() => Adapter.GetConfigurationInfo();

    /// <summary>Gets a machine extra-data value by key. Returns an empty string when the key has no value.</summary>
    public string GetExtraData(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Extra-data key cannot be null, empty or whitespace.", nameof(key));
        return Adapter.GetExtraData(key);
    }

    /// <summary>Gets the keys of all extra-data values stored on the machine.</summary>
    public IReadOnlyList<string> GetExtraDataKeys() => Adapter.GetExtraDataKeys();

    /// <summary>Gets the group paths assigned to this machine.</summary>
    public IReadOnlyList<string> GetGroups() => Adapter.GetGroups();

    /// <summary>Changes the machine name. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Machine name must not be empty.", nameof(name));
        Adapter.SetName(name);
    }

    /// <summary>Changes the machine description. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetDescription(string description)
    {
        if (description is null) throw new ArgumentNullException(nameof(description));
        Adapter.SetDescription(description);
    }

    /// <summary>Changes the guest OS type identifier. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetOSTypeId(string osTypeId)
    {
        if (string.IsNullOrWhiteSpace(osTypeId)) throw new ArgumentException("OS type identifier must not be empty.", nameof(osTypeId));
        Adapter.SetOSTypeId(osTypeId);
    }

    /// <summary>Changes the machine's group paths. An empty sequence clears all groups.</summary>
    public void SetGroups(IEnumerable<string> groups)
    {
        if (groups is null) throw new ArgumentNullException(nameof(groups));
        var values = new List<string>();
        foreach (var group in groups)
        {
            if (string.IsNullOrWhiteSpace(group)) throw new ArgumentException("Group paths must not be null or empty.", nameof(groups));
            values.Add(group);
        }
        Adapter.SetGroups(values);
    }

    /// <summary>Changes the configured virtual CPU count. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetCPUCount(uint cpuCount)
    {
        if (cpuCount == 0) throw new ArgumentOutOfRangeException(nameof(cpuCount), "CPU count must be at least one.");
        Adapter.SetCPUCount(cpuCount);
    }

    /// <summary>Changes the configured memory size in megabytes. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetMemorySize(uint memorySizeMb)
    {
        if (memorySizeMb == 0) throw new ArgumentOutOfRangeException(nameof(memorySizeMb), "Memory size must be at least one megabyte.");
        Adapter.SetMemorySize(memorySizeMb);
    }

    /// <summary>Gets metadata for the current snapshot, or null when the machine has no current snapshot.</summary>
    public VirtualBoxSnapshot? GetCurrentSnapshotInfo() => Adapter.GetCurrentSnapshotInfo();

    /// <summary>Finds a snapshot by its name or identifier and returns its metadata and immediate children.</summary>
    /// <param name="nameOrId">Snapshot name or UUID. Null or empty selects the root snapshot.</param>
    /// <returns>The matching snapshot metadata.</returns>
    /// <exception cref="VirtualBoxComException">The machine has no snapshots or no matching snapshot exists.</exception>
    public VirtualBoxSnapshot FindSnapshotInfo(string? nameOrId = null) => Adapter.FindSnapshotInfo(nameOrId);

    /// <summary>Restores the machine to the specified snapshot.</summary>
    /// <remarks>Restoring a snapshot discards the machine's current state and may revert virtual disk contents.</remarks>
    public VirtualBoxProgress RestoreSnapshot(string snapshotId)
    {
        if (string.IsNullOrWhiteSpace(snapshotId)) throw new ArgumentException("A snapshot identifier is required.", nameof(snapshotId));
        return Adapter.RestoreSnapshot(snapshotId);
    }

    /// <summary>Gets the value, timestamp and flags for a machine guest property.</summary>
    public VirtualBoxGuestProperty GetGuestProperty(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A guest property name is required.", nameof(name));
        return Adapter.GetGuestProperty(name);
    }

    /// <summary>Enumerates machine guest properties matching the supplied VirtualBox patterns.</summary>
    public IReadOnlyList<VirtualBoxGuestProperty> GetGuestProperties(string patterns = "*")
    {
        if (string.IsNullOrWhiteSpace(patterns)) throw new ArgumentException("A guest property pattern is required.", nameof(patterns));
        return Adapter.GetGuestProperties(patterns);
    }

    /// <summary>Sets or updates a guest property in the machine's guest-property store.</summary>
    public void SetGuestProperty(string name, string value, string flags = "")
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A guest property name is required.", nameof(name));
        if (value is null) throw new ArgumentNullException(nameof(value));
        if (flags is null) throw new ArgumentNullException(nameof(flags));
        Adapter.SetGuestProperty(name, value, flags);
    }

    /// <summary>Deletes a guest property from the machine's guest-property store.</summary>
    public void DeleteGuestProperty(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A guest property name is required.", nameof(name));
        Adapter.DeleteGuestProperty(name);
    }

    public IReadOnlyList<VirtualBoxStorageController> GetStorageControllers() => Adapter.GetStorageControllers();

    public IReadOnlyList<VirtualBoxMediumAttachment> GetMediumAttachments() => Adapter.GetMediumAttachments();

    /// <summary>Gets immutable metadata for all machine-level shared folders.</summary>
    public IReadOnlyList<VirtualBoxSharedFolder> GetSharedFolders() => Adapter.GetSharedFolders();
    public IReadOnlyList<VirtualBoxUsbController> GetUsbControllers() => Adapter.GetUsbControllers();
    public VirtualBoxNetworkAdapter GetNetworkAdapter(uint slot) => Adapter.GetNetworkAdapter(slot);
    public IReadOnlyList<VirtualBoxUsbDeviceFilter> GetUsbDeviceFilters() => Adapter.GetUsbDeviceFilters();

    public bool GuestEnteredAcpiMode => Adapter.GuestEnteredAcpiMode;

    public bool PowerButtonHandled => Adapter.PowerButtonHandled;

    public string SessionState => Adapter.SessionState;

    /// <summary>Gets the session process identifier when the session is locked or unlocking; otherwise returns zero.</summary>
    /// <remarks>VirtualBox documents this identifier as valid only while the machine session is Locked or Unlocking.</remarks>
    public uint SessionProcessId => Adapter.SessionState is "Locked" or "Unlocking"
        ? Adapter.SessionProcessId
        : 0;

    /// <summary>Unregisters the machine and deletes its configuration using the selected media cleanup policy.</summary>
    /// <remarks>The returned progress must be waited on or disposed. The default mode preserves attached media; <see cref="VirtualBoxMachineCleanupMode.Full"/> can delete virtual disks and other attached media.</remarks>
    public VirtualBoxProgress UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode cleanupMode = VirtualBoxMachineCleanupMode.UnregisterOnly)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxMachineCleanupMode), cleanupMode))
            throw new ArgumentOutOfRangeException(nameof(cleanupMode), cleanupMode, "Unknown VirtualBox machine cleanup mode.");
        return Adapter.UnregisterAndDeleteConfig(cleanupMode);
    }

    public void SaveSettings() => Adapter.SaveSettings();

    public VirtualBoxProgress Launch(string frontend = "headless", IEnumerable<string>? environmentChanges = null) =>
        Adapter.Launch(frontend, environmentChanges);

    public VirtualBoxProgress SaveState() => Adapter.SaveState();

    public VirtualBoxProgress PowerDown() => Adapter.PowerDown();

    public void Pause() => Adapter.Pause();

    public void Resume() => Adapter.Resume();

    public void Reset() => Adapter.Reset();

    public void SendPowerButton() => Adapter.SendPowerButton();

    public void SendSleepButton() => Adapter.SendSleepButton();

    public VirtualBoxSnapshotOperation TakeSnapshot(string name, string? description = null, bool pause = false) =>
        Adapter.TakeSnapshot(name, description, pause);

    public VirtualBoxProgress DeleteSnapshot(string snapshotId) => Adapter.DeleteSnapshot(snapshotId);

    public void Dispose()
    {
        var adapter = Interlocked.Exchange(ref _adapter, null);
        adapter?.Dispose();
    }

    private IVirtualBoxMachineAdapter Adapter => Volatile.Read(ref _adapter)
        ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
}

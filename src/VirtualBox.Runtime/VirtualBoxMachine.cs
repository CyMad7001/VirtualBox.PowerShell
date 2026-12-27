using System;
using System.Collections.Generic;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine : IDisposable
{
    private readonly object _lifetimeSync = new object();
    private IVirtualBoxMachineAdapter? _adapter;
    private int _isRegistered;

    internal VirtualBoxMachine(IVirtualBoxMachineAdapter adapter) =>
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));

    internal void MarkRegistered() => Interlocked.Exchange(ref _isRegistered, 1);

    private bool IsRegistered => Volatile.Read(ref _isRegistered) != 0;

    /// <summary>Gets the raw VirtualBox 7.2 machine interface.</summary>
    public IMachine Raw => RawObject as IMachine
        ?? throw new NotSupportedException("The Raw property exposes only the VirtualBox 7.2 machine interface. Use RawObject for other release families.");

    /// <summary>Gets the release-specific raw machine COM interface.</summary>
    public object RawObject => Adapter.RawObject;

    /// <summary>
    /// Queries this machine for a generated, release-matched COM interface and returns
    /// an independently owned lease. This exposes the complete Main API surface without
    /// requiring a release-neutral wrapper for every VirtualBox interface.
    /// </summary>
    /// <typeparam name="TInterface">A generated COM interface with an explicit Guid attribute.</typeparam>
    /// <remarks>The returned lease must be disposed. The interface must be implemented by this machine.</remarks>
    public ComObjectLease<TInterface> GetInterface<TInterface>() where TInterface : class
    {
        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            var dispatch = GetDispatchContext(adapter);
            if (!string.Equals(typeof(TInterface).Namespace, dispatch.InteropNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this machine.", nameof(TInterface));
            return ComObjectLease<TInterface>.FromObject(dispatch.RawObject);
        }
    }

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
        if (!IsRegistered) { Adapter.SetName(name); return; }
        ExecuteWrite(
            mutable => MachineRuntimeOperations.SetBstrProperty(name, pointer => mutable.Name(pointer), "IMachine.Name (6.1)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(name, pointer => mutable.Name(pointer), "IMachine.Name (7.0)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(name, pointer => mutable.Name(pointer), "IMachine.Name (7.1)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(name, pointer => mutable.Name(pointer), "IMachine.Name (7.2)"));
    }

    /// <summary>Changes the machine description. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetDescription(string description)
    {
        if (description is null) throw new ArgumentNullException(nameof(description));
        if (!IsRegistered) { Adapter.SetDescription(description); return; }
        ExecuteWrite(
            mutable => MachineRuntimeOperations.SetBstrProperty(description, pointer => mutable.Description(pointer), "IMachine.Description (6.1)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(description, pointer => mutable.Description(pointer), "IMachine.Description (7.0)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(description, pointer => mutable.Description(pointer), "IMachine.Description (7.1)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(description, pointer => mutable.Description(pointer), "IMachine.Description (7.2)"));
    }

    /// <summary>Changes the guest OS type identifier. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetOSTypeId(string osTypeId)
    {
        if (string.IsNullOrWhiteSpace(osTypeId)) throw new ArgumentException("OS type identifier must not be empty.", nameof(osTypeId));
        if (!IsRegistered) { Adapter.SetOSTypeId(osTypeId); return; }
        ExecuteWrite(
            mutable => MachineRuntimeOperations.SetBstrProperty(osTypeId, pointer => mutable.OSTypeId(pointer), "IMachine.OSTypeId (6.1)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(osTypeId, pointer => mutable.OSTypeId(pointer), "IMachine.OSTypeId (7.0)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(osTypeId, pointer => mutable.OSTypeId(pointer), "IMachine.OSTypeId (7.1)"),
            mutable => MachineRuntimeOperations.SetBstrProperty(osTypeId, pointer => mutable.OSTypeId(pointer), "IMachine.OSTypeId (7.2)"));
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

        if (!IsRegistered) { Adapter.SetGroups(values); return; }
        ExecuteWrite(
            mutable => MachineRuntimeOperations.SetBstrArrayProperty(values, pointer => mutable.Groups(pointer), "IMachine.Groups (6.1)"),
            mutable => MachineRuntimeOperations.SetBstrArrayProperty(values, pointer => mutable.Groups(pointer), "IMachine.Groups (7.0)"),
            mutable => MachineRuntimeOperations.SetBstrArrayProperty(values, pointer => mutable.Groups(pointer), "IMachine.Groups (7.1)"),
            mutable => MachineRuntimeOperations.SetBstrArrayProperty(values, pointer => mutable.Groups(pointer), "IMachine.Groups (7.2)"));
    }

    /// <summary>Changes the configured virtual CPU count. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetCPUCount(uint cpuCount)
    {
        if (cpuCount == 0) throw new ArgumentOutOfRangeException(nameof(cpuCount), "CPU count must be at least one.");
        if (!IsRegistered) { Adapter.SetCPUCount(cpuCount); return; }
        ExecuteWrite(
            mutable => MachineRuntimeOperations.SetUIntProperty(cpuCount, value => mutable.CPUCount(value), "IMachine.CPUCount (6.1)"),
            mutable => MachineRuntimeOperations.SetUIntProperty(cpuCount, value => mutable.CPUCount(value), "IMachine.CPUCount (7.0)"),
            mutable => MachineRuntimeOperations.SetUIntProperty(cpuCount, value => mutable.CPUCount(value), "IMachine.CPUCount (7.1)"),
            mutable => MachineRuntimeOperations.SetUIntProperty(cpuCount, value => mutable.CPUCount(value), "IMachine.CPUCount (7.2)"));
    }

    /// <summary>Changes the configured memory size in megabytes. Call <see cref="SaveSettings"/> to persist the change.</summary>
    public void SetMemorySize(uint memorySizeMb)
    {
        if (memorySizeMb == 0) throw new ArgumentOutOfRangeException(nameof(memorySizeMb), "Memory size must be at least one megabyte.");
        if (!IsRegistered) { Adapter.SetMemorySize(memorySizeMb); return; }
        ExecuteWrite(
            mutable => MachineRuntimeOperations.SetUIntProperty(memorySizeMb, value => mutable.MemorySize(value), "IMachine.MemorySize (6.1)"),
            mutable => MachineRuntimeOperations.SetUIntProperty(memorySizeMb, value => mutable.MemorySize(value), "IMachine.MemorySize (7.0)"),
            mutable => MachineRuntimeOperations.SetUIntProperty(memorySizeMb, value => mutable.MemorySize(value), "IMachine.MemorySize (7.1)"),
            mutable => MachineRuntimeOperations.SetUIntProperty(memorySizeMb, value => mutable.MemorySize(value), "IMachine.MemorySize (7.2)"));
    }

    /// <summary>Gets a release-neutral snapshot of machine CPU, memory ballooning, page fusion and I/O cache settings.</summary>
    public VirtualBoxMachinePerformanceConfiguration GetPerformanceConfiguration()
    {
        switch (InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                var machine = (VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject;
                return ReadPerformanceConfiguration(machine,
                    x => { var hr=x.CPUHotPlugEnabled(out var v); return (hr,v); },
                    x => { var hr=x.CPUExecutionCap(out var v); return (hr,v); },
                    x => { var hr=x.MemoryBalloonSize(out var v); return (hr,v); },
                    x => { var hr=x.PageFusionEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheSize(out var v); return (hr,v); });
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                var machine = (VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject;
                return ReadPerformanceConfiguration(machine,
                    x => { var hr=x.CPUHotPlugEnabled(out var v); return (hr,v); },
                    x => { var hr=x.CPUExecutionCap(out var v); return (hr,v); },
                    x => { var hr=x.MemoryBalloonSize(out var v); return (hr,v); },
                    x => { var hr=x.PageFusionEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheSize(out var v); return (hr,v); });
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                var machine = (VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject;
                return ReadPerformanceConfiguration(machine,
                    x => { var hr=x.CPUHotPlugEnabled(out var v); return (hr,v); },
                    x => { var hr=x.CPUExecutionCap(out var v); return (hr,v); },
                    x => { var hr=x.MemoryBalloonSize(out var v); return (hr,v); },
                    x => { var hr=x.PageFusionEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheSize(out var v); return (hr,v); });
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                var machine = (VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject;
                return ReadPerformanceConfiguration(machine,
                    x => { var hr=x.CPUHotPlugEnabled(out var v); return (hr,v); },
                    x => { var hr=x.CPUExecutionCap(out var v); return (hr,v); },
                    x => { var hr=x.MemoryBalloonSize(out var v); return (hr,v); },
                    x => { var hr=x.PageFusionEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheEnabled(out var v); return (hr,v); },
                    x => { var hr=x.IOCacheSize(out var v); return (hr,v); });
            }
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static VirtualBoxMachinePerformanceConfiguration ReadPerformanceConfiguration<TMachine>(TMachine machine,
        Func<TMachine, (int Result, int Value)> getCpuHotPlug,
        Func<TMachine, (int Result, uint Value)> getCpuExecutionCap,
        Func<TMachine, (int Result, uint Value)> getMemoryBalloonSize,
        Func<TMachine, (int Result, int Value)> getPageFusion,
        Func<TMachine, (int Result, int Value)> getIoCacheEnabled,
        Func<TMachine, (int Result, uint Value)> getIoCacheSize)
    {
        var hotPlug = getCpuHotPlug(machine); HResult.ThrowIfFailed(hotPlug.Result, "IMachine.CPUHotPlugEnabled");
        var executionCap = getCpuExecutionCap(machine); HResult.ThrowIfFailed(executionCap.Result, "IMachine.CPUExecutionCap");
        var balloon = getMemoryBalloonSize(machine); HResult.ThrowIfFailed(balloon.Result, "IMachine.MemoryBalloonSize");
        var fusion = getPageFusion(machine); HResult.ThrowIfFailed(fusion.Result, "IMachine.PageFusionEnabled");
        var cacheEnabled = getIoCacheEnabled(machine); HResult.ThrowIfFailed(cacheEnabled.Result, "IMachine.IOCacheEnabled");
        var cacheSize = getIoCacheSize(machine); HResult.ThrowIfFailed(cacheSize.Result, "IMachine.IOCacheSize");
        return new VirtualBoxMachinePerformanceConfiguration(hotPlug.Value != 0, executionCap.Value,
            balloon.Value, fusion.Value != 0, cacheEnabled.Value != 0, cacheSize.Value);
    }

    /// <summary>Enables or disables virtual CPU hot-plug support.</summary>
    public void SetCPUHotPlugEnabled(bool enabled) => ExecuteWrite(
        machine => HResult.ThrowIfFailed(machine.CPUHotPlugEnabled(enabled ? 1 : 0), "IMachine.CPUHotPlugEnabled (6.1)"),
        machine => HResult.ThrowIfFailed(machine.CPUHotPlugEnabled(enabled ? 1 : 0), "IMachine.CPUHotPlugEnabled (7.0)"),
        machine => HResult.ThrowIfFailed(machine.CPUHotPlugEnabled(enabled ? 1 : 0), "IMachine.CPUHotPlugEnabled (7.1)"),
        machine => HResult.ThrowIfFailed(machine.CPUHotPlugEnabled(enabled ? 1 : 0), "IMachine.CPUHotPlugEnabled (7.2)"));

    /// <summary>Sets the maximum percentage of host CPU execution time available to the VM (1-100).</summary>
    public void SetCPUExecutionCap(uint percentage)
    {
        if (percentage < 1 || percentage > 100) throw new ArgumentOutOfRangeException(nameof(percentage), "CPU execution cap must be between 1 and 100 percent.");
        ExecuteWrite(
            machine => HResult.ThrowIfFailed(machine.CPUExecutionCap(percentage), "IMachine.CPUExecutionCap (6.1)"),
            machine => HResult.ThrowIfFailed(machine.CPUExecutionCap(percentage), "IMachine.CPUExecutionCap (7.0)"),
            machine => HResult.ThrowIfFailed(machine.CPUExecutionCap(percentage), "IMachine.CPUExecutionCap (7.1)"),
            machine => HResult.ThrowIfFailed(machine.CPUExecutionCap(percentage), "IMachine.CPUExecutionCap (7.2)"));
    }

    /// <summary>Sets the guest memory balloon size in megabytes.</summary>
    public void SetMemoryBalloonSize(uint megabytes) => ExecuteWrite(
        machine => HResult.ThrowIfFailed(machine.MemoryBalloonSize(megabytes), "IMachine.MemoryBalloonSize (6.1)"),
        machine => HResult.ThrowIfFailed(machine.MemoryBalloonSize(megabytes), "IMachine.MemoryBalloonSize (7.0)"),
        machine => HResult.ThrowIfFailed(machine.MemoryBalloonSize(megabytes), "IMachine.MemoryBalloonSize (7.1)"),
        machine => HResult.ThrowIfFailed(machine.MemoryBalloonSize(megabytes), "IMachine.MemoryBalloonSize (7.2)"));

    /// <summary>Enables or disables page fusion for the VM.</summary>
    public void SetPageFusionEnabled(bool enabled) => ExecuteWrite(
        machine => HResult.ThrowIfFailed(machine.PageFusionEnabled(enabled ? 1 : 0), "IMachine.PageFusionEnabled (6.1)"),
        machine => HResult.ThrowIfFailed(machine.PageFusionEnabled(enabled ? 1 : 0), "IMachine.PageFusionEnabled (7.0)"),
        machine => HResult.ThrowIfFailed(machine.PageFusionEnabled(enabled ? 1 : 0), "IMachine.PageFusionEnabled (7.1)"),
        machine => HResult.ThrowIfFailed(machine.PageFusionEnabled(enabled ? 1 : 0), "IMachine.PageFusionEnabled (7.2)"));

    /// <summary>Enables or disables the virtual disk I/O cache.</summary>
    public void SetIOCacheEnabled(bool enabled) => ExecuteWrite(
        machine => HResult.ThrowIfFailed(machine.IOCacheEnabled(enabled ? 1 : 0), "IMachine.IOCacheEnabled (6.1)"),
        machine => HResult.ThrowIfFailed(machine.IOCacheEnabled(enabled ? 1 : 0), "IMachine.IOCacheEnabled (7.0)"),
        machine => HResult.ThrowIfFailed(machine.IOCacheEnabled(enabled ? 1 : 0), "IMachine.IOCacheEnabled (7.1)"),
        machine => HResult.ThrowIfFailed(machine.IOCacheEnabled(enabled ? 1 : 0), "IMachine.IOCacheEnabled (7.2)"));

    /// <summary>Sets the virtual disk I/O cache size in megabytes.</summary>
    public void SetIOCacheSize(uint megabytes) => ExecuteWrite(
        machine => HResult.ThrowIfFailed(machine.IOCacheSize(megabytes), "IMachine.IOCacheSize (6.1)"),
        machine => HResult.ThrowIfFailed(machine.IOCacheSize(megabytes), "IMachine.IOCacheSize (7.0)"),
        machine => HResult.ThrowIfFailed(machine.IOCacheSize(megabytes), "IMachine.IOCacheSize (7.1)"),
        machine => HResult.ThrowIfFailed(machine.IOCacheSize(megabytes), "IMachine.IOCacheSize (7.2)"));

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

    /// <summary>
    /// Gets the live medium attached at the specified storage-controller port and device slot.
    /// </summary>
    /// <remarks>The returned medium handle owns a COM reference and must be disposed independently.</remarks>
    public VirtualBoxMedium GetMedium(string controllerName, int controllerPort, int device)
    {
        if (string.IsNullOrWhiteSpace(controllerName))
            throw new ArgumentException("A storage-controller name is required.", nameof(controllerName));
        if (controllerPort < 0) throw new ArgumentOutOfRangeException(nameof(controllerPort));
        if (device < 0) throw new ArgumentOutOfRangeException(nameof(device));

        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            var dispatch = GetDispatchContext(adapter);
            using var controllerNameHandle = BStrHandle.Allocate(controllerName);
            var controllerNamePointer = controllerNameHandle.DangerousGetHandle();
            object mediumObject;

            switch (dispatch.InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                {
                    var machine = (VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;
                    var result = machine.GetMedium(controllerNamePointer, controllerPort, device, out var pointer);
                    mediumObject = GetMediumFromPointer<VirtualBox.Interop.V6_1_4.IMedium>(result, pointer, "IMachine.GetMedium (6.1)");
                    break;
                }
                case "VirtualBox.Interop.V7_0_6":
                {
                    var machine = (VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;
                    var result = machine.GetMedium(controllerNamePointer, controllerPort, device, out var pointer);
                    mediumObject = GetMediumFromPointer<VirtualBox.Interop.V7_0_6.IMedium>(result, pointer, "IMachine.GetMedium (7.0)");
                    break;
                }
                case "VirtualBox.Interop.V7_1_8":
                {
                    var machine = (VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;
                    var result = machine.GetMedium(controllerNamePointer, controllerPort, device, out var pointer);
                    mediumObject = GetMediumFromPointer<VirtualBox.Interop.V7_1_8.IMedium>(result, pointer, "IMachine.GetMedium (7.1)");
                    break;
                }
                case "VirtualBox.Interop.V7_2_24":
                {
                    var machine = (VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;
                    var result = machine.GetMedium(controllerNamePointer, controllerPort, device, out var pointer);
                    mediumObject = GetMediumFromPointer<VirtualBox.Interop.V7_2_24.IMedium>(result, pointer, "IMachine.GetMedium (7.2)");
                    break;
                }
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }

            try { return new VirtualBoxMedium(mediumObject, dispatch.InteropNamespace, closeOnDispose: false); }
            catch { ComObjectMarshaller.Release(mediumObject); throw; }
        }
    }

    /// <summary>Gets immutable metadata for all machine-level shared folders.</summary>
    public IReadOnlyList<VirtualBoxSharedFolder> GetSharedFolders() => Adapter.GetSharedFolders();
    public IReadOnlyList<VirtualBoxUsbController> GetUsbControllers() => Adapter.GetUsbControllers();
    public VirtualBoxNetworkAdapter GetNetworkAdapter(uint slot)
    {
        var adapter = Adapter.GetNetworkAdapter(slot);
        PopulateExtendedNetworkAdapterProperties(slot, adapter);
        return adapter;
    }

    /// <summary>Gets an independently owned, release-matched COM interface for a network adapter slot.</summary>
    /// <typeparam name="TInterface">A generated COM interface implemented by the network adapter, normally INetworkAdapter.</typeparam>
    /// <remarks>The interface must belong to the same generated release namespace as this machine. Dispose the returned lease.</remarks>
    public ComObjectLease<TInterface> GetNetworkAdapterInterface<TInterface>(uint slot) where TInterface : class
    {
        var interfaceType = typeof(TInterface);
        if (!interfaceType.IsInterface || !interfaceType.IsImport ||
            !Attribute.IsDefined(interfaceType, typeof(System.Runtime.InteropServices.GuidAttribute), inherit: false))
            throw new ArgumentException("The requested type must be a generated COM interface with an explicit Guid attribute.", nameof(TInterface));

        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            var interopNamespace = InteropNamespace;
            if (!string.Equals(interfaceType.Namespace, interopNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this machine.", nameof(TInterface));

            int result;
            IntPtr pointer;
            switch (interopNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                    result = ((VirtualBox.Interop.V6_1_4.IMachine)adapter.RawObject).GetNetworkAdapter(slot, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetNetworkAdapter (6.1)");
                case "VirtualBox.Interop.V7_0_6":
                    result = ((VirtualBox.Interop.V7_0_6.IMachine)adapter.RawObject).GetNetworkAdapter(slot, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetNetworkAdapter (7.0)");
                case "VirtualBox.Interop.V7_1_8":
                    result = ((VirtualBox.Interop.V7_1_8.IMachine)adapter.RawObject).GetNetworkAdapter(slot, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetNetworkAdapter (7.1)");
                case "VirtualBox.Interop.V7_2_24":
                    result = ((VirtualBox.Interop.V7_2_24.IMachine)adapter.RawObject).GetNetworkAdapter(slot, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetNetworkAdapter (7.2)");
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
        }
    }

    /// <summary>Gets an independently owned, release-matched COM interface for a storage controller by name.</summary>
    /// <typeparam name="TInterface">A generated COM interface implemented by the storage controller, normally IStorageController.</typeparam>
    /// <remarks>The interface must belong to the same generated release namespace as this machine. Dispose the returned lease.</remarks>
    public ComObjectLease<TInterface> GetStorageControllerInterface<TInterface>(string name) where TInterface : class
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A storage-controller name is required.", nameof(name));

        var interfaceType = typeof(TInterface);
        if (!interfaceType.IsInterface || !interfaceType.IsImport ||
            !Attribute.IsDefined(interfaceType, typeof(System.Runtime.InteropServices.GuidAttribute), inherit: false))
            throw new ArgumentException("The requested type must be a generated COM interface with an explicit Guid attribute.", nameof(TInterface));

        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            var interopNamespace = InteropNamespace;
            if (!string.Equals(interfaceType.Namespace, interopNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this machine.", nameof(TInterface));

            using var nameHandle = BStrHandle.Allocate(name);
            var namePointer = nameHandle.DangerousGetHandle();
            int result;
            IntPtr pointer;
            switch (interopNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                    result = ((VirtualBox.Interop.V6_1_4.IMachine)adapter.RawObject).GetStorageControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByName (6.1)");
                case "VirtualBox.Interop.V7_0_6":
                    result = ((VirtualBox.Interop.V7_0_6.IMachine)adapter.RawObject).GetStorageControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByName (7.0)");
                case "VirtualBox.Interop.V7_1_8":
                    result = ((VirtualBox.Interop.V7_1_8.IMachine)adapter.RawObject).GetStorageControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByName (7.1)");
                case "VirtualBox.Interop.V7_2_24":
                    result = ((VirtualBox.Interop.V7_2_24.IMachine)adapter.RawObject).GetStorageControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByName (7.2)");
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
        }
    }

    /// <summary>Gets an independently owned, release-matched COM interface for a storage controller by bus and instance.</summary>
    /// <typeparam name="TInterface">A generated COM interface implemented by the storage controller, normally IStorageController.</typeparam>
    /// <remarks>The interface must belong to the same generated release namespace as this machine. Dispose the returned lease.</remarks>
    public ComObjectLease<TInterface> GetStorageControllerInterface<TInterface>(VirtualBoxStorageBus bus, uint instance)
        where TInterface : class
    {
        if (!Enum.IsDefined(typeof(VirtualBoxStorageBus), bus))
            throw new ArgumentOutOfRangeException(nameof(bus), bus, "Unknown VirtualBox storage bus.");

        var interfaceType = typeof(TInterface);
        if (!interfaceType.IsInterface || !interfaceType.IsImport ||
            !Attribute.IsDefined(interfaceType, typeof(System.Runtime.InteropServices.GuidAttribute), inherit: false))
            throw new ArgumentException("The requested type must be a generated COM interface with an explicit Guid attribute.", nameof(TInterface));

        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            var interopNamespace = InteropNamespace;
            if (!string.Equals(interfaceType.Namespace, interopNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this machine.", nameof(TInterface));

            int result;
            IntPtr pointer;
            switch (interopNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                    result = ((VirtualBox.Interop.V6_1_4.IMachine)adapter.RawObject).GetStorageControllerByInstance((VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, instance, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByInstance (6.1)");
                case "VirtualBox.Interop.V7_0_6":
                    result = ((VirtualBox.Interop.V7_0_6.IMachine)adapter.RawObject).GetStorageControllerByInstance((VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, instance, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByInstance (7.0)");
                case "VirtualBox.Interop.V7_1_8":
                    result = ((VirtualBox.Interop.V7_1_8.IMachine)adapter.RawObject).GetStorageControllerByInstance((VirtualBox.Interop.V7_1_8.StorageBus)(int)bus, instance, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByInstance (7.1)");
                case "VirtualBox.Interop.V7_2_24":
                    result = ((VirtualBox.Interop.V7_2_24.IMachine)adapter.RawObject).GetStorageControllerByInstance((VirtualBox.Interop.V7_2_24.StorageBus)(int)bus, instance, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetStorageControllerByInstance (7.2)");
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
        }
    }

    private static ComObjectLease<TInterface> CreateOwnedInterfaceLease<TInterface>(int resultCode, IntPtr pointer, string operation)
        where TInterface : class
    {
        if (resultCode < 0)
        {
            if (pointer != IntPtr.Zero) System.Runtime.InteropServices.Marshal.Release(pointer);
            HResult.ThrowIfFailed(resultCode, operation);
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException(operation + " succeeded without returning a COM interface.");

        return new ComObjectLease<TInterface>(ComObjectMarshaller.FromOwnedIUnknown<TInterface>(pointer));
    }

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

    public void SaveSettings()
    {
        if (!IsRegistered)
        {
            switch (InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject).SaveSettings(), "IMachine.SaveSettings (6.1)");
                    break;
                case "VirtualBox.Interop.V7_0_6":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject).SaveSettings(), "IMachine.SaveSettings (7.0)");
                    break;
                case "VirtualBox.Interop.V7_1_8":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject).SaveSettings(), "IMachine.SaveSettings (7.1)");
                    break;
                case "VirtualBox.Interop.V7_2_24":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject).SaveSettings(), "IMachine.SaveSettings (7.2)");
                    break;
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
            return;
        }

        ExecuteWrite(_ => { }, _ => { }, _ => { }, _ => { });
    }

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
        IVirtualBoxMachineAdapter? adapter;
        lock (_lifetimeSync)
        {
            adapter = _adapter;
            _adapter = null;
        }

        adapter?.Dispose();
    }

    private void ExecuteWrite(
        Action<VirtualBox.Interop.V6_1_4.IMachine> operation61,
        Action<VirtualBox.Interop.V7_0_6.IMachine> operation70,
        Action<VirtualBox.Interop.V7_1_8.IMachine> operation71,
        Action<VirtualBox.Interop.V7_2_24.IMachine> operation72)
    {
        switch (InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                VirtualBoxMachineWriteLock.ExecuteV61((VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject, operation61);
                break;
            case "VirtualBox.Interop.V7_0_6":
                VirtualBoxMachineWriteLock.ExecuteV70((VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject, operation70);
                break;
            case "VirtualBox.Interop.V7_1_8":
                VirtualBoxMachineWriteLock.ExecuteV71((VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject, operation71);
                break;
            case "VirtualBox.Interop.V7_2_24":
                VirtualBoxMachineWriteLock.ExecuteV72((VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject, operation72);
                break;
            default:
                throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static object GetMediumFromPointer<TInterface>(int resultCode, IntPtr pointer, string operation)
        where TInterface : class
    {
        if (resultCode < 0)
        {
            if (pointer != IntPtr.Zero) System.Runtime.InteropServices.Marshal.Release(pointer);
            HResult.ThrowIfFailed(resultCode, operation);
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException(operation + " succeeded without returning a medium interface.");

        return ComObjectMarshaller.FromIUnknown<TInterface>(pointer);
    }

    private string InteropNamespace => GetDispatchContext(Adapter).InteropNamespace;

    private static (object RawObject, string InteropNamespace) GetDispatchContext(IVirtualBoxMachineAdapter adapter)
    {
        if (adapter is null) throw new ArgumentNullException(nameof(adapter));
        var genericArguments = adapter.GetType().GetGenericArguments();
        if (genericArguments.Length != 1)
            throw new NotSupportedException("The machine adapter does not expose a release-specific interop type.");
        var interopNamespace = genericArguments[0].Namespace;
        if (string.IsNullOrWhiteSpace(interopNamespace))
            throw new NotSupportedException("The machine adapter's interop type does not declare a release namespace.");
        return (adapter.RawObject, interopNamespace);
    }

    private IVirtualBoxMachineAdapter Adapter => Volatile.Read(ref _adapter)
        ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
}

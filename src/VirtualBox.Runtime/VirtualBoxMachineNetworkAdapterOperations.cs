using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Applies one or more network-adapter configuration updates.</summary>
    /// <remarks>
    /// Registered machines are write-locked once for the complete update and settings are
    /// saved before unlock. For an unregistered machine the creation object is updated
    /// directly; call SaveSettings before registering it.
    /// Enum values are passed by name because the available adapter and attachment enum
    /// members differ between VirtualBox release families.
    /// </remarks>
    public void SetNetworkAdapterConfiguration(uint slot, VirtualBoxNetworkAdapterConfiguration configuration)
    {
        if (configuration is null) throw new ArgumentNullException(nameof(configuration));
        if (!configuration.HasChanges)
            throw new ArgumentException("At least one network-adapter setting must be supplied.", nameof(configuration));
        if (configuration.AdapterType is not null && string.IsNullOrWhiteSpace(configuration.AdapterType))
            throw new ArgumentException("An adapter type is required.", nameof(configuration));
        if (configuration.MACAddress is not null && string.IsNullOrWhiteSpace(configuration.MACAddress))
            throw new ArgumentException("A MAC address cannot be empty.", nameof(configuration));
        if (configuration.AttachmentType is not null && string.IsNullOrWhiteSpace(configuration.AttachmentType))
            throw new ArgumentException("An attachment type is required.", nameof(configuration));
        if (configuration.PromiscuousModePolicy is not null && string.IsNullOrWhiteSpace(configuration.PromiscuousModePolicy))
            throw new ArgumentException("A promiscuous-mode policy is required.", nameof(configuration));
        if (configuration.Properties is not null)
        {
            foreach (var property in configuration.Properties)
            {
                if (string.IsNullOrWhiteSpace(property.Key))
                    throw new ArgumentException("Network adapter property names cannot be empty.", nameof(configuration));
                if (property.Value is null)
                    throw new ArgumentException($"Network adapter property '{property.Key}' cannot have a null value.", nameof(configuration));
            }
        }

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => ApplyNetworkAdapterConfigurationV61(mutable, slot, configuration),
                mutable => ApplyNetworkAdapterConfigurationV70(mutable, slot, configuration),
                mutable => ApplyNetworkAdapterConfigurationV71(mutable, slot, configuration),
                mutable => ApplyNetworkAdapterConfigurationV72(mutable, slot, configuration));
            return;
        }

        var machineDispatch = GetDispatchContext(Adapter);

        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                ApplyNetworkAdapterConfigurationV61(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject), slot, configuration);
                break;
            case "VirtualBox.Interop.V7_0_6":
                ApplyNetworkAdapterConfigurationV70(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject), slot, configuration);
                break;
            case "VirtualBox.Interop.V7_1_8":
                ApplyNetworkAdapterConfigurationV71(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject), slot, configuration);
                break;
            case "VirtualBox.Interop.V7_2_24":
                ApplyNetworkAdapterConfigurationV72(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject), slot, configuration);
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    /// <summary>Reads one driver-specific network-adapter property.</summary>
    public string GetNetworkAdapterProperty(uint slot, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A property name is required.", nameof(name));
        var value = string.Empty;
        var machineDispatch = GetDispatchContext(Adapter);
        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                WithNetworkAdapter(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
                    adapter => value = ReadNetworkAdapterProperty(adapter, name,
                        (VirtualBox.Interop.V6_1_4.INetworkAdapter item, IntPtr key, out IntPtr result) => item.GetProperty(key, out result)));
                break;
            case "VirtualBox.Interop.V7_0_6":
                WithNetworkAdapter(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
                    adapter => value = ReadNetworkAdapterProperty(adapter, name,
                        (VirtualBox.Interop.V7_0_6.INetworkAdapter item, IntPtr key, out IntPtr result) => item.GetProperty(key, out result)));
                break;
            case "VirtualBox.Interop.V7_1_8":
                WithNetworkAdapter(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
                    adapter => value = ReadNetworkAdapterProperty(adapter, name,
                        (VirtualBox.Interop.V7_1_8.INetworkAdapter item, IntPtr key, out IntPtr result) => item.GetProperty(key, out result)));
                break;
            case "VirtualBox.Interop.V7_2_24":
                WithNetworkAdapter(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
                    adapter => value = ReadNetworkAdapterProperty(adapter, name,
                        (VirtualBox.Interop.V7_2_24.INetworkAdapter item, IntPtr key, out IntPtr result) => item.GetProperty(key, out result)));
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
        return value;
    }

    /// <summary>Sets one driver-specific network-adapter property using the normal machine write-lock path.</summary>
    public void SetNetworkAdapterProperty(uint slot, string name, string value)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A property name is required.", nameof(name));
        if (value is null) throw new ArgumentNullException(nameof(value));
        SetNetworkAdapterConfiguration(slot, new VirtualBoxNetworkAdapterConfiguration
        {
            Properties = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal) { [name] = value }
        });
    }

    private delegate int NetworkAdapterPropertyGetter<TAdapter>(TAdapter adapter, IntPtr name, out IntPtr value);

    private static string ReadNetworkAdapterProperty<TAdapter>(
        TAdapter adapter, string name, NetworkAdapterPropertyGetter<TAdapter> getter)
    {
        using var propertyName = BStrHandle.Allocate(name);
        var result = getter(adapter, propertyName.DangerousGetHandle(), out var valuePointer);
        using var propertyValue = BStrHandle.FromOwned(valuePointer);
        HResult.ThrowIfFailed(result, "INetworkAdapter.GetProperty");
        return propertyValue.ToManagedString() ?? string.Empty;
    }

    private delegate int NetworkAdapterBstrGetter<TAdapter>(TAdapter adapter, out IntPtr value);
    private delegate int NetworkAdapterUIntGetter<TAdapter>(TAdapter adapter, out uint value);

    private static string? ReadOptionalNetworkAdapterBStr<TAdapter>(
        TAdapter adapter, NetworkAdapterBstrGetter<TAdapter> getter, string operation)
    {
        try
        {
            return ReadNetworkAdapterBStr(adapter, getter, operation);
        }
        catch (VirtualBoxComException exception) when (exception.ErrorCode == unchecked((int)0x80004001))
        {
            // The API contract exposes this property, but some VirtualBox builds
            // return E_NOTIMPL. Preserve the rest of the adapter snapshot.
            return null;
        }
    }

    private static string ReadNetworkAdapterBStr<TAdapter>(
        TAdapter adapter, NetworkAdapterBstrGetter<TAdapter> getter, string operation)
    {
        var result = getter(adapter, out var pointer);
        using var handle = BStrHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        return handle.ToManagedString() ?? string.Empty;
    }

    private static uint ReadNetworkAdapterUInt<TAdapter>(
        TAdapter adapter, NetworkAdapterUIntGetter<TAdapter> getter, string operation)
    {
        var result = getter(adapter, out var value);
        HResult.ThrowIfFailed(result, operation);
        return value;
    }

    private void PopulateExtendedNetworkAdapterProperties(uint slot, VirtualBoxNetworkAdapter snapshot)
    {
        var machineDispatch = GetDispatchContext(Adapter);
        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                WithNetworkAdapter(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
                    adapter =>
                    {
                        snapshot.CloudNetwork = ReadNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out IntPtr value) => item.CloudNetwork(out value),
                            "INetworkAdapter.CloudNetwork");
                        snapshot.LineSpeed = ReadNetworkAdapterUInt(adapter,
                            (VirtualBox.Interop.V6_1_4.INetworkAdapter item, out uint value) => item.LineSpeed(out value),
                            "INetworkAdapter.LineSpeed");
                    });
                break;
            case "VirtualBox.Interop.V7_0_6":
                WithNetworkAdapter(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
                    adapter =>
                    {
                        snapshot.CloudNetwork = ReadNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr value) => item.CloudNetwork(out value),
                            "INetworkAdapter.CloudNetwork");
                        snapshot.HostOnlyNetwork = ReadOptionalNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out IntPtr value) => item.HostOnlyNetwork(out value),
                            "INetworkAdapter.HostOnlyNetwork");
                        snapshot.LineSpeed = ReadNetworkAdapterUInt(adapter,
                            (VirtualBox.Interop.V7_0_6.INetworkAdapter item, out uint value) => item.LineSpeed(out value),
                            "INetworkAdapter.LineSpeed");
                    });
                break;
            case "VirtualBox.Interop.V7_1_8":
                WithNetworkAdapter(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
                    adapter =>
                    {
                        snapshot.CloudNetwork = ReadNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr value) => item.CloudNetwork(out value),
                            "INetworkAdapter.CloudNetwork");
                        snapshot.HostOnlyNetwork = ReadOptionalNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out IntPtr value) => item.HostOnlyNetwork(out value),
                            "INetworkAdapter.HostOnlyNetwork");
                        snapshot.LineSpeed = ReadNetworkAdapterUInt(adapter,
                            (VirtualBox.Interop.V7_1_8.INetworkAdapter item, out uint value) => item.LineSpeed(out value),
                            "INetworkAdapter.LineSpeed");
                    });
                break;
            case "VirtualBox.Interop.V7_2_24":
                WithNetworkAdapter(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject), slot,
                    (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
                    adapter =>
                    {
                        snapshot.CloudNetwork = ReadNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr value) => item.CloudNetwork(out value),
                            "INetworkAdapter.CloudNetwork");
                        snapshot.HostOnlyNetwork = ReadOptionalNetworkAdapterBStr(adapter,
                            (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out IntPtr value) => item.HostOnlyNetwork(out value),
                            "INetworkAdapter.HostOnlyNetwork");
                        snapshot.LineSpeed = ReadNetworkAdapterUInt(adapter,
                            (VirtualBox.Interop.V7_2_24.INetworkAdapter item, out uint value) => item.LineSpeed(out value),
                            "INetworkAdapter.LineSpeed");
                    });
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    private delegate int GetNetworkAdapterDelegate<TMachine>(TMachine machine, uint slot, out IntPtr adapterPointer);

    private static void WithNetworkAdapter<TMachine, TAdapter>(
        TMachine machine,
        uint slot,
        GetNetworkAdapterDelegate<TMachine> getNetworkAdapter,
        Func<IntPtr, TAdapter> createAdapter,
        Action<TAdapter> operation)
        where TAdapter : class
    {
        var result = getNetworkAdapter(machine, slot, out var pointer);
        if (result < 0)
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, "IMachine.GetNetworkAdapter");
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException("IMachine.GetNetworkAdapter succeeded without returning an INetworkAdapter interface pointer.");

        // FromIUnknown consumes/releases the returned interface pointer and creates the RCW.
        var adapter = createAdapter(pointer);
        try
        {
            operation(adapter);
        }
        finally
        {
            ComObjectMarshaller.Release(adapter);
        }
    }

    private static void ApplyNetworkAdapterConfigurationV61(
        VirtualBox.Interop.V6_1_4.IMachine machine, uint slot, VirtualBoxNetworkAdapterConfiguration configuration)
    {
        if (configuration.HostOnlyNetwork is not null)
            throw new NotSupportedException("INetworkAdapter.HostOnlyNetwork is not available in VirtualBox 6.1.");
        WithNetworkAdapter(machine, slot,
            (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
            adapter => ApplyNetworkAdapterConfiguration(
                adapter, configuration,
                value => ParseEnum<VirtualBox.Interop.V6_1_4.NetworkAdapterType>(value, nameof(configuration.AdapterType)),
                value => ParseEnum<VirtualBox.Interop.V6_1_4.NetworkAttachmentType>(value, nameof(configuration.AttachmentType)),
                value => ParseEnum<VirtualBox.Interop.V6_1_4.NetworkAdapterPromiscModePolicy>(value, nameof(configuration.PromiscuousModePolicy)),
                (item, value) => item.AdapterType(value),
                (item, value) => item.Enabled(value),
                (item, value) => item.MACAddress(value),
                (item, value) => item.AttachmentType(value),
                (item, value) => item.BridgedInterface(value),
                (item, value) => item.HostOnlyInterface(value),
                (item, value) => item.InternalNetwork(value),
                (item, value) => item.NATNetwork(value),
                (item, value) => item.GenericDriver(value),
                (item, value) => item.CableConnected(value),
                (item, value) => item.PromiscModePolicy(value),
                (item, value) => item.TraceEnabled(value),
                (item, value) => item.TraceFile(value),
                (item, value) => item.BootPriority(value),
                (item, value) => item.BandwidthGroup(value),
                (item, value) => item.CloudNetwork(value),
                null,
                (item, value) => item.LineSpeed(value),
                (item, key, value) => item.SetProperty(key, value)));
    }
    private static void ApplyNetworkAdapterConfigurationV70(
        VirtualBox.Interop.V7_0_6.IMachine machine, uint slot, VirtualBoxNetworkAdapterConfiguration configuration) =>
        WithNetworkAdapter(machine, slot,
            (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
            adapter => ApplyNetworkAdapterConfiguration(
                adapter, configuration,
                value => ParseEnum<VirtualBox.Interop.V7_0_6.NetworkAdapterType>(value, nameof(configuration.AdapterType)),
                value => ParseEnum<VirtualBox.Interop.V7_0_6.NetworkAttachmentType>(value, nameof(configuration.AttachmentType)),
                value => ParseEnum<VirtualBox.Interop.V7_0_6.NetworkAdapterPromiscModePolicy>(value, nameof(configuration.PromiscuousModePolicy)),
                (item, value) => item.AdapterType(value),
                (item, value) => item.Enabled(value),
                (item, value) => item.MACAddress(value),
                (item, value) => item.AttachmentType(value),
                (item, value) => item.BridgedInterface(value),
                (item, value) => item.HostOnlyInterface(value),
                (item, value) => item.InternalNetwork(value),
                (item, value) => item.NATNetwork(value),
                (item, value) => item.GenericDriver(value),
                (item, value) => item.CableConnected(value),
                (item, value) => item.PromiscModePolicy(value),
                (item, value) => item.TraceEnabled(value),
                (item, value) => item.TraceFile(value),
                (item, value) => item.BootPriority(value),
                (item, value) => item.BandwidthGroup(value),
                (item, value) => item.CloudNetwork(value),
                (item, value) => item.HostOnlyNetwork(value),
                (item, value) => item.LineSpeed(value),
                (item, key, value) => item.SetProperty(key, value)));
    private static void ApplyNetworkAdapterConfigurationV71(
        VirtualBox.Interop.V7_1_8.IMachine machine, uint slot, VirtualBoxNetworkAdapterConfiguration configuration) =>
        WithNetworkAdapter(machine, slot,
            (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
            adapter => ApplyNetworkAdapterConfiguration(
                adapter, configuration,
                value => ParseEnum<VirtualBox.Interop.V7_1_8.NetworkAdapterType>(value, nameof(configuration.AdapterType)),
                value => ParseEnum<VirtualBox.Interop.V7_1_8.NetworkAttachmentType>(value, nameof(configuration.AttachmentType)),
                value => ParseEnum<VirtualBox.Interop.V7_1_8.NetworkAdapterPromiscModePolicy>(value, nameof(configuration.PromiscuousModePolicy)),
                (item, value) => item.AdapterType(value),
                (item, value) => item.Enabled(value),
                (item, value) => item.MACAddress(value),
                (item, value) => item.AttachmentType(value),
                (item, value) => item.BridgedInterface(value),
                (item, value) => item.HostOnlyInterface(value),
                (item, value) => item.InternalNetwork(value),
                (item, value) => item.NATNetwork(value),
                (item, value) => item.GenericDriver(value),
                (item, value) => item.CableConnected(value),
                (item, value) => item.PromiscModePolicy(value),
                (item, value) => item.TraceEnabled(value),
                (item, value) => item.TraceFile(value),
                (item, value) => item.BootPriority(value),
                (item, value) => item.BandwidthGroup(value),
                (item, value) => item.CloudNetwork(value),
                (item, value) => item.HostOnlyNetwork(value),
                (item, value) => item.LineSpeed(value),
                (item, key, value) => item.SetProperty(key, value)));
    private static void ApplyNetworkAdapterConfigurationV72(
        VirtualBox.Interop.V7_2_24.IMachine machine, uint slot, VirtualBoxNetworkAdapterConfiguration configuration) =>
        WithNetworkAdapter(machine, slot,
            (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
            adapter => ApplyNetworkAdapterConfiguration(
                adapter, configuration,
                value => ParseEnum<VirtualBox.Interop.V7_2_24.NetworkAdapterType>(value, nameof(configuration.AdapterType)),
                value => ParseEnum<VirtualBox.Interop.V7_2_24.NetworkAttachmentType>(value, nameof(configuration.AttachmentType)),
                value => ParseEnum<VirtualBox.Interop.V7_2_24.NetworkAdapterPromiscModePolicy>(value, nameof(configuration.PromiscuousModePolicy)),
                (item, value) => item.AdapterType(value),
                (item, value) => item.Enabled(value),
                (item, value) => item.MACAddress(value),
                (item, value) => item.AttachmentType(value),
                (item, value) => item.BridgedInterface(value),
                (item, value) => item.HostOnlyInterface(value),
                (item, value) => item.InternalNetwork(value),
                (item, value) => item.NATNetwork(value),
                (item, value) => item.GenericDriver(value),
                (item, value) => item.CableConnected(value),
                (item, value) => item.PromiscModePolicy(value),
                (item, value) => item.TraceEnabled(value),
                (item, value) => item.TraceFile(value),
                (item, value) => item.BootPriority(value),
                (item, value) => item.BandwidthGroup(value),
                (item, value) => item.CloudNetwork(value),
                (item, value) => item.HostOnlyNetwork(value),
                (item, value) => item.LineSpeed(value),
                (item, key, value) => item.SetProperty(key, value)));

    private static void ApplyNetworkAdapterConfiguration<TAdapter, TAdapterType, TAttachmentType, TPromiscuousPolicy>(
        TAdapter adapter,
        VirtualBoxNetworkAdapterConfiguration configuration,
        Func<string, TAdapterType> parseAdapterType,
        Func<string, TAttachmentType> parseAttachmentType,
        Func<string, TPromiscuousPolicy> parsePromiscuousPolicy,
        Func<TAdapter, TAdapterType, int> setAdapterType,
        Func<TAdapter, int, int> setEnabled,
        Func<TAdapter, IntPtr, int> setMacAddress,
        Func<TAdapter, TAttachmentType, int> setAttachmentType,
        Func<TAdapter, IntPtr, int> setBridgedInterface,
        Func<TAdapter, IntPtr, int> setHostOnlyInterface,
        Func<TAdapter, IntPtr, int> setInternalNetwork,
        Func<TAdapter, IntPtr, int> setNatNetwork,
        Func<TAdapter, IntPtr, int> setGenericDriver,
        Func<TAdapter, int, int> setCableConnected,
        Func<TAdapter, TPromiscuousPolicy, int> setPromiscuousPolicy,
        Func<TAdapter, int, int> setTraceEnabled,
        Func<TAdapter, IntPtr, int> setTraceFile,
        Func<TAdapter, uint, int> setBootPriority,
        Func<TAdapter, IntPtr, int> setBandwidthGroup,
        Func<TAdapter, IntPtr, int> setCloudNetwork,
        Func<TAdapter, IntPtr, int>? setHostOnlyNetwork,
        Func<TAdapter, uint, int> setLineSpeed,
        Func<TAdapter, IntPtr, IntPtr, int> setProperty)
    {
        if (configuration.AdapterType is not null)
            HResult.ThrowIfFailed(setAdapterType(adapter, parseAdapterType(configuration.AdapterType)), "INetworkAdapter.AdapterType");
        if (configuration.AttachmentType is not null)
            HResult.ThrowIfFailed(setAttachmentType(adapter, parseAttachmentType(configuration.AttachmentType)), "INetworkAdapter.AttachmentType");
        if (configuration.MACAddress is not null)
            SetBStr(adapter, configuration.MACAddress, setMacAddress, "INetworkAdapter.MACAddress");
        if (configuration.BridgedInterface is not null)
            SetBStr(adapter, configuration.BridgedInterface, setBridgedInterface, "INetworkAdapter.BridgedInterface");
        if (configuration.HostOnlyInterface is not null)
            SetBStr(adapter, configuration.HostOnlyInterface, setHostOnlyInterface, "INetworkAdapter.HostOnlyInterface");
        if (configuration.InternalNetwork is not null)
            SetBStr(adapter, configuration.InternalNetwork, setInternalNetwork, "INetworkAdapter.InternalNetwork");
        if (configuration.NATNetwork is not null)
            SetBStr(adapter, configuration.NATNetwork, setNatNetwork, "INetworkAdapter.NATNetwork");
        if (configuration.GenericDriver is not null)
            SetBStr(adapter, configuration.GenericDriver, setGenericDriver, "INetworkAdapter.GenericDriver");
        if (configuration.CableConnected.HasValue)
            HResult.ThrowIfFailed(setCableConnected(adapter, configuration.CableConnected.Value ? 1 : 0), "INetworkAdapter.CableConnected");
        if (configuration.PromiscuousModePolicy is not null)
            HResult.ThrowIfFailed(setPromiscuousPolicy(adapter, parsePromiscuousPolicy(configuration.PromiscuousModePolicy)), "INetworkAdapter.PromiscModePolicy");
        if (configuration.TraceFile is not null)
            SetBStr(adapter, configuration.TraceFile, setTraceFile, "INetworkAdapter.TraceFile");
        if (configuration.TraceEnabled.HasValue)
            HResult.ThrowIfFailed(setTraceEnabled(adapter, configuration.TraceEnabled.Value ? 1 : 0), "INetworkAdapter.TraceEnabled");
        if (configuration.BandwidthGroup is not null)
            SetBStr(adapter, configuration.BandwidthGroup, setBandwidthGroup, "INetworkAdapter.BandwidthGroup");
        if (configuration.BootPriority.HasValue)
            HResult.ThrowIfFailed(setBootPriority(adapter, configuration.BootPriority.Value), "INetworkAdapter.BootPriority");
        if (configuration.CloudNetwork is not null)
            SetBStr(adapter, configuration.CloudNetwork, setCloudNetwork, "INetworkAdapter.CloudNetwork");
        if (configuration.HostOnlyNetwork is not null)
        {
            if (setHostOnlyNetwork is null)
                throw new NotSupportedException("INetworkAdapter.HostOnlyNetwork is not available in VirtualBox 6.1.");
            try
            {
                SetBStr(adapter, configuration.HostOnlyNetwork, setHostOnlyNetwork, "INetworkAdapter.HostOnlyNetwork");
            }
            catch (VirtualBoxComException exception) when (exception.ErrorCode == unchecked((int)0x80004001))
            {
                throw new NotSupportedException(
                    "The active VirtualBox COM server exposes INetworkAdapter.HostOnlyNetwork but does not implement it.",
                    exception);
            }
        }
        if (configuration.LineSpeed.HasValue)
            HResult.ThrowIfFailed(setLineSpeed(adapter, configuration.LineSpeed.Value), "INetworkAdapter.LineSpeed");
        if (configuration.Properties is not null)
        {
            foreach (var property in configuration.Properties)
            {
                using var name = BStrHandle.Allocate(property.Key);
                using var value = BStrHandle.Allocate(property.Value);
                HResult.ThrowIfFailed(setProperty(adapter, name.DangerousGetHandle(), value.DangerousGetHandle()), "INetworkAdapter.SetProperty");
            }
        }
        if (configuration.Enabled.HasValue)
            HResult.ThrowIfFailed(setEnabled(adapter, configuration.Enabled.Value ? 1 : 0), "INetworkAdapter.Enabled");
    }

    private static void SetBStr<TAdapter>(TAdapter adapter, string value, Func<TAdapter, IntPtr, int> setter, string operation)
    {
        using var handle = BStrHandle.Allocate(value);
        HResult.ThrowIfFailed(setter(adapter, handle.DangerousGetHandle()), operation);
    }

    private static TEnum ParseEnum<TEnum>(string value, string parameterName)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse(value, ignoreCase: true, out TEnum parsed) || !Enum.IsDefined(typeof(TEnum), parsed))
            throw new ArgumentException($"'{value}' is not a supported {typeof(TEnum).Name} value for this VirtualBox release.", parameterName);
        return parsed;
    }
}

using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    private delegate int GetNatEngineDelegate<TAdapter>(TAdapter adapter, out IntPtr pointer);
    private delegate int NatBstrGetter<T>(T engine, out IntPtr pointer);
    private delegate int NatBstrSetter<T>(T engine, IntPtr pointer);
    private delegate int NatUIntGetter<T>(T engine, out uint value);
    private delegate int NatUIntSetter<T>(T engine, uint value);
    private delegate int NatBoolGetter<T>(T engine, out int value);
    private delegate int NatBoolSetter<T>(T engine, int value);
    private delegate int NatRedirectsGetter<T>(T engine, out IntPtr pointer);
    private delegate int NatGetNetworkSettings<T>(T engine, out uint mtu, out uint socketSend, out uint socketReceive, out uint tcpWindowSend, out uint tcpWindowReceive);
    private delegate int NatSetNetworkSettings<T>(T engine, uint mtu, uint socketSend, uint socketReceive, uint tcpWindowSend, uint tcpWindowReceive);
    private delegate int NatAddRedirect<T>(T engine, IntPtr name, int protocol, IntPtr hostIP, ushort hostPort, IntPtr guestIP, ushort guestPort);
    private delegate int NatRemoveRedirect<T>(T engine, IntPtr name);

    /// <summary>Reads the NAT engine associated with a network adapter.</summary>
    public VirtualBoxNatEngine GetNetworkAdapterNatEngine(uint slot)
    {
        switch (InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                return GetNatEngine((VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject, slot,
                    (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
                    (VirtualBox.Interop.V6_1_4.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATEngine>(pointer),
                    ReadNatEngineV61);
            case "VirtualBox.Interop.V7_0_6":
                return GetNatEngine((VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject, slot,
                    (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
                    (VirtualBox.Interop.V7_0_6.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATEngine>(pointer),
                    ReadNatEngineV70);
            case "VirtualBox.Interop.V7_1_8":
                return GetNatEngine((VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject, slot,
                    (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
                    (VirtualBox.Interop.V7_1_8.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATEngine>(pointer),
                    ReadNatEngineV71);
            case "VirtualBox.Interop.V7_2_24":
                return GetNatEngine((VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject, slot,
                    (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
                    (VirtualBox.Interop.V7_2_24.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATEngine>(pointer),
                    ReadNatEngineV72);
            default:
                throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Applies a partial NAT engine update. Call SaveSettings to persist the change.</summary>
    public void SetNetworkAdapterNatEngineConfiguration(uint slot, VirtualBoxNatEngineConfiguration configuration)
    {
        if (configuration is null) throw new ArgumentNullException(nameof(configuration));
        if (!configuration.HasChanges) throw new ArgumentException("At least one NAT engine setting must be supplied.", nameof(configuration));

        if (IsRegistered)
        {
            ExecuteWrite(
                machine => ApplyNatEngineConfigurationV61(machine, slot, configuration),
                machine => ApplyNatEngineConfigurationV70(machine, slot, configuration),
                machine => ApplyNatEngineConfigurationV71(machine, slot, configuration),
                machine => ApplyNatEngineConfigurationV72(machine, slot, configuration));
            return;
        }

        switch (InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": ApplyNatEngineConfigurationV61((VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject, slot, configuration); break;
            case "VirtualBox.Interop.V7_0_6": ApplyNatEngineConfigurationV70((VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject, slot, configuration); break;
            case "VirtualBox.Interop.V7_1_8": ApplyNatEngineConfigurationV71((VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject, slot, configuration); break;
            case "VirtualBox.Interop.V7_2_24": ApplyNatEngineConfigurationV72((VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject, slot, configuration); break;
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Adds a NAT port-forwarding rule. Call SaveSettings to persist the change.</summary>
    public void AddNetworkAdapterNatRedirect(uint slot, VirtualBoxNatRedirect redirect)
    {
        if (redirect is null) throw new ArgumentNullException(nameof(redirect));
        if (IsRegistered)
        {
            ExecuteWrite(
                machine => AddNatRedirectV61(machine, slot, redirect),
                machine => AddNatRedirectV70(machine, slot, redirect),
                machine => AddNatRedirectV71(machine, slot, redirect),
                machine => AddNatRedirectV72(machine, slot, redirect));
            return;
        }

        switch (InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": AddNatRedirectV61((VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject, slot, redirect); break;
            case "VirtualBox.Interop.V7_0_6": AddNatRedirectV70((VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject, slot, redirect); break;
            case "VirtualBox.Interop.V7_1_8": AddNatRedirectV71((VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject, slot, redirect); break;
            case "VirtualBox.Interop.V7_2_24": AddNatRedirectV72((VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject, slot, redirect); break;
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Removes a named NAT port-forwarding rule. Call SaveSettings to persist the change.</summary>
    public void RemoveNetworkAdapterNatRedirect(uint slot, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A NAT redirect name is required.", nameof(name));
        if (IsRegistered)
        {
            ExecuteWrite(
                machine => RemoveNatRedirectV61(machine, slot, name),
                machine => RemoveNatRedirectV70(machine, slot, name),
                machine => RemoveNatRedirectV71(machine, slot, name),
                machine => RemoveNatRedirectV72(machine, slot, name));
            return;
        }

        switch (InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": RemoveNatRedirectV61((VirtualBox.Interop.V6_1_4.IMachine)Adapter.RawObject, slot, name); break;
            case "VirtualBox.Interop.V7_0_6": RemoveNatRedirectV70((VirtualBox.Interop.V7_0_6.IMachine)Adapter.RawObject, slot, name); break;
            case "VirtualBox.Interop.V7_1_8": RemoveNatRedirectV71((VirtualBox.Interop.V7_1_8.IMachine)Adapter.RawObject, slot, name); break;
            case "VirtualBox.Interop.V7_2_24": RemoveNatRedirectV72((VirtualBox.Interop.V7_2_24.IMachine)Adapter.RawObject, slot, name); break;
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static VirtualBoxNatEngine GetNatEngine<TMachine, TAdapter, TNatEngine>(
        TMachine machine,
        uint slot,
        GetNetworkAdapterDelegate<TMachine> getAdapter,
        Func<IntPtr, TAdapter> createAdapter,
        GetNatEngineDelegate<TAdapter> getNatEngine,
        Func<IntPtr, TNatEngine> createNatEngine,
        Func<TNatEngine, VirtualBoxNatEngine> read)
        where TAdapter : class
        where TNatEngine : class
    {
        VirtualBoxNatEngine? result = null;
        WithMachineNatEngine(machine, slot, getAdapter, createAdapter, getNatEngine, createNatEngine,
            engine => result = read(engine));
        return result ?? throw new InvalidOperationException("The NAT engine read completed without producing a snapshot.");
    }

    private static void WithMachineNatEngine<TMachine, TAdapter, TNatEngine>(
        TMachine machine,
        uint slot,
        GetNetworkAdapterDelegate<TMachine> getAdapter,
        Func<IntPtr, TAdapter> createAdapter,
        GetNatEngineDelegate<TAdapter> getNatEngine,
        Func<IntPtr, TNatEngine> createNatEngine,
        Action<TNatEngine> operation)
        where TAdapter : class
        where TNatEngine : class
    {
        WithNetworkAdapter(machine, slot, getAdapter, createAdapter,
            adapter => WithNatEngine(adapter, getNatEngine, createNatEngine, operation));
    }

    private static void WithNatEngine<TAdapter, TNatEngine>(
        TAdapter adapter,
        GetNatEngineDelegate<TAdapter> getNatEngine,
        Func<IntPtr, TNatEngine> createNatEngine,
        Action<TNatEngine> operation)
        where TAdapter : class
        where TNatEngine : class
    {
        var result = getNatEngine(adapter, out var pointer);
        if (result < 0)
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, "INetworkAdapter.NATEngine");
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException("INetworkAdapter.NATEngine succeeded without returning an INATEngine interface pointer.");

        var engine = createNatEngine(pointer);
        try
        {
            operation(engine);
        }
        finally
        {
            ComObjectMarshaller.Release(engine);
        }
    }

    private static VirtualBoxNatEngine ReadNatEngineV61(VirtualBox.Interop.V6_1_4.INATEngine engine) =>
        ReadNatEngine<VirtualBox.Interop.V6_1_4.INATEngine>(engine,
            (VirtualBox.Interop.V6_1_4.INATEngine item, out IntPtr pointer) => item.Network(out pointer),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out IntPtr pointer) => item.HostIP(out pointer),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out IntPtr pointer) => item.TFTPPrefix(out pointer),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out IntPtr pointer) => item.TFTPBootFile(out pointer),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out IntPtr pointer) => item.TFTPNextServer(out pointer),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out uint value) => item.AliasMode(out value),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out int value) => item.DNSPassDomain(out value),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out int value) => item.DNSProxy(out value),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out int value) => item.DNSUseHostResolver(out value),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out IntPtr pointer) => item.Redirects(out pointer),
            (VirtualBox.Interop.V6_1_4.INATEngine item, out uint mtu, out uint send, out uint receive, out uint tcpSend, out uint tcpReceive) => item.GetNetworkSettings(out mtu, out send, out receive, out tcpSend, out tcpReceive),
            null, null, null, null, null, null);

    private static VirtualBoxNatEngine ReadNatEngineV70(VirtualBox.Interop.V7_0_6.INATEngine engine) =>
        ReadNatEngine<VirtualBox.Interop.V7_0_6.INATEngine>(engine,
            (VirtualBox.Interop.V7_0_6.INATEngine item, out IntPtr pointer) => item.Network(out pointer),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out IntPtr pointer) => item.HostIP(out pointer),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out IntPtr pointer) => item.TFTPPrefix(out pointer),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out IntPtr pointer) => item.TFTPBootFile(out pointer),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out IntPtr pointer) => item.TFTPNextServer(out pointer),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out uint value) => item.AliasMode(out value),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out int value) => item.DNSPassDomain(out value),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out int value) => item.DNSProxy(out value),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out int value) => item.DNSUseHostResolver(out value),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out IntPtr pointer) => item.Redirects(out pointer),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out uint mtu, out uint send, out uint receive, out uint tcpSend, out uint tcpReceive) => item.GetNetworkSettings(out mtu, out send, out receive, out tcpSend, out tcpReceive),
            (VirtualBox.Interop.V7_0_6.INATEngine item, out int value) => item.LocalhostReachable(out value), null, null, null, null, null);

    private static VirtualBoxNatEngine ReadNatEngineV71(VirtualBox.Interop.V7_1_8.INATEngine engine) =>
        ReadNatEngine<VirtualBox.Interop.V7_1_8.INATEngine>(engine,
            (VirtualBox.Interop.V7_1_8.INATEngine item, out IntPtr pointer) => item.Network(out pointer),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out IntPtr pointer) => item.HostIP(out pointer),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out IntPtr pointer) => item.TFTPPrefix(out pointer),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out IntPtr pointer) => item.TFTPBootFile(out pointer),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out IntPtr pointer) => item.TFTPNextServer(out pointer),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out uint value) => item.AliasMode(out value),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out int value) => item.DNSPassDomain(out value),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out int value) => item.DNSProxy(out value),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out int value) => item.DNSUseHostResolver(out value),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out IntPtr pointer) => item.Redirects(out pointer),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out uint mtu, out uint send, out uint receive, out uint tcpSend, out uint tcpReceive) => item.GetNetworkSettings(out mtu, out send, out receive, out tcpSend, out tcpReceive),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out int value) => item.LocalhostReachable(out value),
            (VirtualBox.Interop.V7_1_8.INATEngine item, out int value) => item.ForwardBroadcast(out value),
            null, null, null, null);

    private static VirtualBoxNatEngine ReadNatEngineV72(VirtualBox.Interop.V7_2_24.INATEngine engine) =>
        ReadNatEngine<VirtualBox.Interop.V7_2_24.INATEngine>(engine,
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.Network(out pointer),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.HostIP(out pointer),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.TFTPPrefix(out pointer),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.TFTPBootFile(out pointer),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.TFTPNextServer(out pointer),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out uint value) => item.AliasMode(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.DNSPassDomain(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.DNSProxy(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.DNSUseHostResolver(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.Redirects(out pointer),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out uint mtu, out uint send, out uint receive, out uint tcpSend, out uint tcpReceive) => item.GetNetworkSettings(out mtu, out send, out receive, out tcpSend, out tcpReceive),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.LocalhostReachable(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.ForwardBroadcast(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.EnableTFTP(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out uint value) => item.NatMRU(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out int value) => item.IPv6Enabled(out value),
            (VirtualBox.Interop.V7_2_24.INATEngine item, out IntPtr pointer) => item.IPv6Prefix(out pointer));

    private static VirtualBoxNatEngine ReadNatEngine<T>(
        T engine,
        NatBstrGetter<T> networkGetter,
        NatBstrGetter<T> hostIPGetter,
        NatBstrGetter<T> tftpPrefixGetter,
        NatBstrGetter<T> tftpBootFileGetter,
        NatBstrGetter<T> tftpNextServerGetter,
        NatUIntGetter<T> aliasModeGetter,
        NatBoolGetter<T> dnsPassDomainGetter,
        NatBoolGetter<T> dnsProxyGetter,
        NatBoolGetter<T> dnsUseHostResolverGetter,
        NatRedirectsGetter<T> redirectsGetter,
        NatGetNetworkSettings<T> networkSettingsGetter,
        NatBoolGetter<T>? localhostReachableGetter,
        NatBoolGetter<T>? forwardBroadcastGetter,
        NatBoolGetter<T>? enableTFTPGetter,
        NatUIntGetter<T>? natMRUGetter,
        NatBoolGetter<T>? ipv6EnabledGetter,
        NatBstrGetter<T>? ipv6PrefixGetter)
    {
        var settingsResult = networkSettingsGetter(engine, out var mtu, out var socketSend, out var socketReceive, out var tcpWindowSend, out var tcpWindowReceive);
        HResult.ThrowIfFailed(settingsResult, "INATEngine.GetNetworkSettings");

        var redirectsResult = redirectsGetter(engine, out var redirectsPointer);
        using var redirectsHandle = ComSafeArrayHandle.FromOwned(redirectsPointer);
        HResult.ThrowIfFailed(redirectsResult, "INATEngine.Redirects");
        var redirects = ComSafeArrayMarshaller.ReadBstrArray(redirectsHandle);

        return new VirtualBoxNatEngine(
            ReadNatBstr(engine, networkGetter, "INATEngine.Network"),
            ReadNatBstr(engine, hostIPGetter, "INATEngine.HostIP"),
            ReadNatBstr(engine, tftpPrefixGetter, "INATEngine.TFTPPrefix"),
            ReadNatBstr(engine, tftpBootFileGetter, "INATEngine.TFTPBootFile"),
            ReadNatBstr(engine, tftpNextServerGetter, "INATEngine.TFTPNextServer"),
            (VirtualBoxNatAliasMode)ReadNatUInt(engine, aliasModeGetter, "INATEngine.AliasMode"),
            ReadNatBool(engine, dnsPassDomainGetter, "INATEngine.DNSPassDomain"),
            ReadNatBool(engine, dnsProxyGetter, "INATEngine.DNSProxy"),
            ReadNatBool(engine, dnsUseHostResolverGetter, "INATEngine.DNSUseHostResolver"),
            redirects,
            new VirtualBoxNatNetworkSettings
            {
                Mtu = mtu,
                SocketSend = socketSend,
                SocketReceive = socketReceive,
                TcpWindowSend = tcpWindowSend,
                TcpWindowReceive = tcpWindowReceive
            },
            localhostReachableGetter is null ? null : ReadOptionalNatBool(engine, localhostReachableGetter, "INATEngine.LocalhostReachable"),
            forwardBroadcastGetter is null ? null : ReadOptionalNatBool(engine, forwardBroadcastGetter, "INATEngine.ForwardBroadcast"),
            enableTFTPGetter is null ? null : ReadOptionalNatBool(engine, enableTFTPGetter, "INATEngine.EnableTFTP"),
            natMRUGetter is null ? null : ReadOptionalNatUInt(engine, natMRUGetter, "INATEngine.NatMRU"),
            ipv6EnabledGetter is null ? null : ReadOptionalNatBool(engine, ipv6EnabledGetter, "INATEngine.IPv6Enabled"),
            ipv6PrefixGetter is null ? null : ReadOptionalNatBstr(engine, ipv6PrefixGetter, "INATEngine.IPv6Prefix"));
    }

    private static string ReadNatBstr<T>(T engine, NatBstrGetter<T> getter, string operation)
    {
        var result = getter(engine, out var pointer);
        using var value = BStrHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        return value.ToManagedString() ?? string.Empty;
    }

    private static uint ReadNatUInt<T>(T engine, NatUIntGetter<T> getter, string operation)
    {
        var result = getter(engine, out var value);
        HResult.ThrowIfFailed(result, operation);
        return value;
    }

    private static bool ReadNatBool<T>(T engine, NatBoolGetter<T> getter, string operation)
    {
        var result = getter(engine, out var value);
        HResult.ThrowIfFailed(result, operation);
        return value != 0;
    }

    private static bool? ReadOptionalNatBool<T>(T engine, NatBoolGetter<T> getter, string operation)
    {
        try { return ReadNatBool(engine, getter, operation); }
        catch (VirtualBoxComException exception) when (exception.ErrorCode == unchecked((int)0x80004001)) { return null; }
    }

    private static uint? ReadOptionalNatUInt<T>(T engine, NatUIntGetter<T> getter, string operation)
    {
        try { return ReadNatUInt(engine, getter, operation); }
        catch (VirtualBoxComException exception) when (exception.ErrorCode == unchecked((int)0x80004001)) { return null; }
    }

    private static string? ReadOptionalNatBstr<T>(T engine, NatBstrGetter<T> getter, string operation)
    {
        try { return ReadNatBstr(engine, getter, operation); }
        catch (VirtualBoxComException exception) when (exception.ErrorCode == unchecked((int)0x80004001)) { return null; }
    }

    private static void ThrowNatIfNotImplemented(int result, string operation)
    {
        try { HResult.ThrowIfFailed(result, operation); }
        catch (VirtualBoxComException exception) when (exception.ErrorCode == unchecked((int)0x80004001))
        {
            throw new NotSupportedException(operation + " is exposed by the VirtualBox API but is not implemented by the active COM server.", exception);
        }
    }

    private static void ApplyNatEngineConfigurationV61(VirtualBox.Interop.V6_1_4.IMachine machine, uint slot, VirtualBoxNatEngineConfiguration configuration) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V6_1_4.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATEngine>(pointer),
            engine => ApplyNatEngineConfiguration(engine, configuration,
                (item, pointer) => item.Network(pointer),
                (item, pointer) => item.HostIP(pointer),
                (item, pointer) => item.TFTPPrefix(pointer),
                (item, pointer) => item.TFTPBootFile(pointer),
                (item, pointer) => item.TFTPNextServer(pointer),
                (item, value) => item.AliasMode(value),
                (item, value) => item.DNSPassDomain(value),
                (item, value) => item.DNSProxy(value),
                (item, value) => item.DNSUseHostResolver(value),
                null, null, null, null, null, null,
                (item, mtu, send, receive, tcpSend, tcpReceive) => item.SetNetworkSettings(mtu, send, receive, tcpSend, tcpReceive)));

    private static void ApplyNatEngineConfigurationV70(VirtualBox.Interop.V7_0_6.IMachine machine, uint slot, VirtualBoxNatEngineConfiguration configuration) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_0_6.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATEngine>(pointer),
            engine => ApplyNatEngineConfiguration(engine, configuration,
                (item, pointer) => item.Network(pointer),
                (item, pointer) => item.HostIP(pointer),
                (item, pointer) => item.TFTPPrefix(pointer),
                (item, pointer) => item.TFTPBootFile(pointer),
                (item, pointer) => item.TFTPNextServer(pointer),
                (item, value) => item.AliasMode(value),
                (item, value) => item.DNSPassDomain(value),
                (item, value) => item.DNSProxy(value),
                (item, value) => item.DNSUseHostResolver(value),
                (item, value) => item.LocalhostReachable(value),
                null, null, null, null, null,
                (item, mtu, send, receive, tcpSend, tcpReceive) => item.SetNetworkSettings(mtu, send, receive, tcpSend, tcpReceive)));

    private static void ApplyNatEngineConfigurationV71(VirtualBox.Interop.V7_1_8.IMachine machine, uint slot, VirtualBoxNatEngineConfiguration configuration) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_1_8.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATEngine>(pointer),
            engine => ApplyNatEngineConfiguration(engine, configuration,
                (item, pointer) => item.Network(pointer),
                (item, pointer) => item.HostIP(pointer),
                (item, pointer) => item.TFTPPrefix(pointer),
                (item, pointer) => item.TFTPBootFile(pointer),
                (item, pointer) => item.TFTPNextServer(pointer),
                (item, value) => item.AliasMode(value),
                (item, value) => item.DNSPassDomain(value),
                (item, value) => item.DNSProxy(value),
                (item, value) => item.DNSUseHostResolver(value),
                (item, value) => item.LocalhostReachable(value),
                (item, value) => item.ForwardBroadcast(value),
                null, null, null, null,
                (item, mtu, send, receive, tcpSend, tcpReceive) => item.SetNetworkSettings(mtu, send, receive, tcpSend, tcpReceive)));

    private static void ApplyNatEngineConfigurationV72(VirtualBox.Interop.V7_2_24.IMachine machine, uint slot, VirtualBoxNatEngineConfiguration configuration) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_2_24.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATEngine>(pointer),
            engine => ApplyNatEngineConfiguration(engine, configuration,
                (item, pointer) => item.Network(pointer),
                (item, pointer) => item.HostIP(pointer),
                (item, pointer) => item.TFTPPrefix(pointer),
                (item, pointer) => item.TFTPBootFile(pointer),
                (item, pointer) => item.TFTPNextServer(pointer),
                (item, value) => item.AliasMode(value),
                (item, value) => item.DNSPassDomain(value),
                (item, value) => item.DNSProxy(value),
                (item, value) => item.DNSUseHostResolver(value),
                (item, value) => item.LocalhostReachable(value),
                (item, value) => item.ForwardBroadcast(value),
                (item, value) => item.EnableTFTP(value),
                (item, value) => item.NatMRU(value),
                (item, value) => item.IPv6Enabled(value),
                (item, pointer) => item.IPv6Prefix(pointer),
                (item, mtu, send, receive, tcpSend, tcpReceive) => item.SetNetworkSettings(mtu, send, receive, tcpSend, tcpReceive)));

    private static void ApplyNatEngineConfiguration<T>(
        T engine,
        VirtualBoxNatEngineConfiguration configuration,
        NatBstrSetter<T> setNetwork,
        NatBstrSetter<T> setHostIP,
        NatBstrSetter<T> setTftpPrefix,
        NatBstrSetter<T> setTftpBootFile,
        NatBstrSetter<T> setTftpNextServer,
        NatUIntSetter<T> setAliasMode,
        NatBoolSetter<T> setDnsPassDomain,
        NatBoolSetter<T> setDnsProxy,
        NatBoolSetter<T> setDnsUseHostResolver,
        NatBoolSetter<T>? setLocalhostReachable,
        NatBoolSetter<T>? setForwardBroadcast,
        NatBoolSetter<T>? setEnableTFTP,
        NatUIntSetter<T>? setNatMRU,
        NatBoolSetter<T>? setIPv6Enabled,
        NatBstrSetter<T>? setIPv6Prefix,
        NatSetNetworkSettings<T> setNetworkSettings)
    {
        EnsureNatOptionAvailable(configuration.LocalhostReachable.HasValue, setLocalhostReachable is not null, "LocalhostReachable", "7.0");
        EnsureNatOptionAvailable(configuration.ForwardBroadcast.HasValue, setForwardBroadcast is not null, "ForwardBroadcast", "7.1");
        EnsureNatOptionAvailable(configuration.EnableTFTP.HasValue, setEnableTFTP is not null, "EnableTFTP", "7.2");
        EnsureNatOptionAvailable(configuration.NatMRU.HasValue, setNatMRU is not null, "NatMRU", "7.2");
        EnsureNatOptionAvailable(configuration.IPv6Enabled.HasValue, setIPv6Enabled is not null, "IPv6Enabled", "7.2");
        EnsureNatOptionAvailable(configuration.IPv6Prefix is not null, setIPv6Prefix is not null, "IPv6Prefix", "7.2");

        if (configuration.Network is not null) SetNatBstr(engine, configuration.Network, setNetwork, "INATEngine.Network");
        if (configuration.HostIP is not null) SetNatBstr(engine, configuration.HostIP, setHostIP, "INATEngine.HostIP");
        if (configuration.TFTPPrefix is not null) SetNatBstr(engine, configuration.TFTPPrefix, setTftpPrefix, "INATEngine.TFTPPrefix");
        if (configuration.TFTPBootFile is not null) SetNatBstr(engine, configuration.TFTPBootFile, setTftpBootFile, "INATEngine.TFTPBootFile");
        if (configuration.TFTPNextServer is not null) SetNatBstr(engine, configuration.TFTPNextServer, setTftpNextServer, "INATEngine.TFTPNextServer");
        if (configuration.AliasMode.HasValue) SetNatUInt(engine, (uint)configuration.AliasMode.Value, setAliasMode, "INATEngine.AliasMode");
        if (configuration.DNSPassDomain.HasValue) SetNatBool(engine, configuration.DNSPassDomain.Value, setDnsPassDomain, "INATEngine.DNSPassDomain");
        if (configuration.DNSProxy.HasValue) SetNatBool(engine, configuration.DNSProxy.Value, setDnsProxy, "INATEngine.DNSProxy");
        if (configuration.DNSUseHostResolver.HasValue) SetNatBool(engine, configuration.DNSUseHostResolver.Value, setDnsUseHostResolver, "INATEngine.DNSUseHostResolver");
        if (configuration.LocalhostReachable.HasValue) SetNatBool(engine, configuration.LocalhostReachable.Value, setLocalhostReachable!, "INATEngine.LocalhostReachable");
        if (configuration.ForwardBroadcast.HasValue) SetNatBool(engine, configuration.ForwardBroadcast.Value, setForwardBroadcast!, "INATEngine.ForwardBroadcast");
        if (configuration.EnableTFTP.HasValue) SetNatBool(engine, configuration.EnableTFTP.Value, setEnableTFTP!, "INATEngine.EnableTFTP");
        if (configuration.NatMRU.HasValue) SetNatUInt(engine, configuration.NatMRU.Value, setNatMRU!, "INATEngine.NatMRU");
        if (configuration.IPv6Enabled.HasValue) SetNatBool(engine, configuration.IPv6Enabled.Value, setIPv6Enabled!, "INATEngine.IPv6Enabled");
        if (configuration.IPv6Prefix is not null) SetNatBstr(engine, configuration.IPv6Prefix, setIPv6Prefix!, "INATEngine.IPv6Prefix");

        if (configuration.NetworkSettings is not null)
        {
            var settings = configuration.NetworkSettings;
            ThrowNatIfNotImplemented(setNetworkSettings(engine, settings.Mtu, settings.SocketSend, settings.SocketReceive, settings.TcpWindowSend, settings.TcpWindowReceive), "INATEngine.SetNetworkSettings");
        }
    }

    private static void EnsureNatOptionAvailable(bool requested, bool available, string property, string firstVersion)
    {
        if (requested && !available)
            throw new NotSupportedException("INATEngine." + property + " is not available before VirtualBox " + firstVersion + ".");
    }

    private static void SetNatBstr<T>(T engine, string value, NatBstrSetter<T> setter, string operation)
    {
        using var bstr = BStrHandle.Allocate(value);
        ThrowNatIfNotImplemented(setter(engine, bstr.DangerousGetHandle()), operation);
    }

    private static void SetNatBool<T>(T engine, bool value, NatBoolSetter<T> setter, string operation) =>
        ThrowNatIfNotImplemented(setter(engine, value ? 1 : 0), operation);

    private static void SetNatUInt<T>(T engine, uint value, NatUIntSetter<T> setter, string operation) =>
        ThrowNatIfNotImplemented(setter(engine, value), operation);

    private static void AddNatRedirectV61(VirtualBox.Interop.V6_1_4.IMachine machine, uint slot, VirtualBoxNatRedirect redirect) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V6_1_4.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATEngine>(pointer),
            engine => AddNatRedirect(engine, redirect, (item, name, protocol, hostIP, hostPort, guestIP, guestPort) =>
                item.AddRedirect(name, (VirtualBox.Interop.V6_1_4.NATProtocol)protocol, hostIP, hostPort, guestIP, guestPort)));

    private static void AddNatRedirectV70(VirtualBox.Interop.V7_0_6.IMachine machine, uint slot, VirtualBoxNatRedirect redirect) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_0_6.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATEngine>(pointer),
            engine => AddNatRedirect(engine, redirect, (item, name, protocol, hostIP, hostPort, guestIP, guestPort) =>
                item.AddRedirect(name, (VirtualBox.Interop.V7_0_6.NATProtocol)protocol, hostIP, hostPort, guestIP, guestPort)));

    private static void AddNatRedirectV71(VirtualBox.Interop.V7_1_8.IMachine machine, uint slot, VirtualBoxNatRedirect redirect) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_1_8.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATEngine>(pointer),
            engine => AddNatRedirect(engine, redirect, (item, name, protocol, hostIP, hostPort, guestIP, guestPort) =>
                item.AddRedirect(name, (VirtualBox.Interop.V7_1_8.NATProtocol)protocol, hostIP, hostPort, guestIP, guestPort)));

    private static void AddNatRedirectV72(VirtualBox.Interop.V7_2_24.IMachine machine, uint slot, VirtualBoxNatRedirect redirect) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_2_24.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATEngine>(pointer),
            engine => AddNatRedirect(engine, redirect, (item, name, protocol, hostIP, hostPort, guestIP, guestPort) =>
                item.AddRedirect(name, (VirtualBox.Interop.V7_2_24.NATProtocol)protocol, hostIP, hostPort, guestIP, guestPort)));

    private static void AddNatRedirect<T>(T engine, VirtualBoxNatRedirect redirect, NatAddRedirect<T> add)
    {
        using var name = BStrHandle.Allocate(redirect.Name);
        using var hostIP = BStrHandle.Allocate(redirect.HostIP);
        using var guestIP = BStrHandle.Allocate(redirect.GuestIP);
        ThrowNatIfNotImplemented(
            add(engine, name.DangerousGetHandle(), (int)redirect.Protocol, hostIP.DangerousGetHandle(), redirect.HostPort, guestIP.DangerousGetHandle(), redirect.GuestPort),
            "INATEngine.AddRedirect");
    }

    private static void RemoveNatRedirectV61(VirtualBox.Interop.V6_1_4.IMachine machine, uint slot, string name) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V6_1_4.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V6_1_4.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATEngine>(pointer),
            engine => RemoveNatRedirect(engine, name, (item, pointer) => item.RemoveRedirect(pointer)));

    private static void RemoveNatRedirectV70(VirtualBox.Interop.V7_0_6.IMachine machine, uint slot, string name) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_0_6.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_0_6.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATEngine>(pointer),
            engine => RemoveNatRedirect(engine, name, (item, pointer) => item.RemoveRedirect(pointer)));

    private static void RemoveNatRedirectV71(VirtualBox.Interop.V7_1_8.IMachine machine, uint slot, string name) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_1_8.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_1_8.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATEngine>(pointer),
            engine => RemoveNatRedirect(engine, name, (item, pointer) => item.RemoveRedirect(pointer)));

    private static void RemoveNatRedirectV72(VirtualBox.Interop.V7_2_24.IMachine machine, uint slot, string name) =>
        WithMachineNatEngine(machine, slot,
            (VirtualBox.Interop.V7_2_24.IMachine item, uint adapterSlot, out IntPtr pointer) => item.GetNetworkAdapter(adapterSlot, out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INetworkAdapter>(pointer),
            (VirtualBox.Interop.V7_2_24.INetworkAdapter adapter, out IntPtr pointer) => adapter.NATEngine(out pointer),
            pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATEngine>(pointer),
            engine => RemoveNatRedirect(engine, name, (item, pointer) => item.RemoveRedirect(pointer)));

    private static void RemoveNatRedirect<T>(T engine, string name, NatRemoveRedirect<T> remove)
    {
        using var bstr = BStrHandle.Allocate(name);
        ThrowNatIfNotImplemented(remove(engine, bstr.DangerousGetHandle()), "INATEngine.RemoveRedirect");
    }
}

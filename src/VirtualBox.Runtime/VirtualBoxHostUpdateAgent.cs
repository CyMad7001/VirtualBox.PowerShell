using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public enum VirtualBoxHostUpdateAgentKind { Host = 0, ExtensionPack = 1, GuestAdditions = 2 }
public enum VirtualBoxUpdateState { Invalid = 0, Available = 1, NotAvailable = 2, Downloading = 3, Downloaded = 4, Installing = 5, Installed = 6, UserInteraction = 7, Canceled = 8, Maintenance = 9, Error = 10 }
public enum VirtualBoxUpdateChannel { Invalid = 0, Stable = 1, All = 2, WithBetas = 3, WithTesting = 4 }

/// <summary>An immutable snapshot of a VirtualBox 7.x update agent.</summary>
public sealed class VirtualBoxUpdateAgentInfo
{
    internal VirtualBoxUpdateAgentInfo(string name, uint order, IReadOnlyList<string> dependsOn, string version, string downloadUrl, string webUrl, string releaseNotes, bool enabled, bool hidden, VirtualBoxUpdateState state, uint checkFrequency, VirtualBoxUpdateChannel channel, string repositoryUrl, string lastCheckDate, uint checkCount, bool isCheckNeeded, IReadOnlyList<VirtualBoxUpdateChannel> supportedChannels)
    {
        Name=name; Order=order; DependsOn=new List<string>(dependsOn).AsReadOnly(); Version=version; DownloadUrl=downloadUrl; WebUrl=webUrl; ReleaseNotes=releaseNotes; Enabled=enabled; Hidden=hidden; State=state; CheckFrequency=checkFrequency; Channel=channel; RepositoryUrl=repositoryUrl; LastCheckDate=lastCheckDate; CheckCount=checkCount; IsCheckNeeded=isCheckNeeded; SupportedChannels = new List<VirtualBoxUpdateChannel>(supportedChannels).AsReadOnly();
    }
    public string Name { get; }
    public uint Order { get; }
    public IReadOnlyList<string> DependsOn { get; }
    public string Version { get; }
    public string DownloadUrl { get; }
    public string WebUrl { get; }
    public string ReleaseNotes { get; }
    public bool Enabled { get; }
    public bool Hidden { get; }
    public VirtualBoxUpdateState State { get; }
    public uint CheckFrequency { get; }
    public VirtualBoxUpdateChannel Channel { get; }
    public string RepositoryUrl { get; }
    public string LastCheckDate { get; }
    public uint CheckCount { get; }
    public bool IsCheckNeeded { get; }
    public IReadOnlyList<VirtualBoxUpdateChannel> SupportedChannels { get; }
}

/// <summary>Queries host update-agent metadata without retaining COM references.</summary>
public static class VirtualBoxHostUpdateAgentExtensions
{
    private const int E_NOTIMPL = unchecked((int)0x80004001);

    private delegate int HostAgentGetter<THost>(THost host, VirtualBoxHostUpdateAgentKind kind, out IntPtr pointer);
    private delegate int ValueReader<TAgent, TValue>(TAgent agent, out TValue value);

    /// <summary>Gets an immutable snapshot of the requested host update agent.</summary>
    /// <exception cref="NotSupportedException">VirtualBox 6.1 does not expose host update agents.</exception>
    public static VirtualBoxUpdateAgentInfo GetHostUpdateAgentInfo(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind)
    {
        if (connection is null) throw new ArgumentNullException(nameof(connection));
        if (!Enum.IsDefined(typeof(VirtualBoxHostUpdateAgentKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Version.TryParse(connection.Version, out var version) || version.Major != 7 || version.Minor > 2)
            throw new NotSupportedException($"Host update agents are not supported by VirtualBox version '{connection.Version}'.");

        switch (version.Minor)
        {
            case 0:
                using (var host = connection.GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return ReadAgent<VirtualBox.Interop.V7_0_6.IUpdateAgent>(kind, GetPointer(host.Value, kind, (VirtualBox.Interop.V7_0_6.IHost h, VirtualBoxHostUpdateAgentKind k, out IntPtr p) => GetAgent(h, k, out p)), Snapshot);
            case 1:
                using (var host = connection.GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return ReadAgent<VirtualBox.Interop.V7_1_8.IUpdateAgent>(kind, GetPointer(host.Value, kind, (VirtualBox.Interop.V7_1_8.IHost h, VirtualBoxHostUpdateAgentKind k, out IntPtr p) => GetAgent(h, k, out p)), Snapshot);
            case 2:
                using (var host = connection.GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return ReadAgent<VirtualBox.Interop.V7_2_24.IUpdateAgent>(kind, GetPointer(host.Value, kind, (VirtualBox.Interop.V7_2_24.IHost h, VirtualBoxHostUpdateAgentKind k, out IntPtr p) => GetAgent(h, k, out p)), Snapshot);
            default:
                throw new NotSupportedException($"Host update agents are not supported by VirtualBox version '{connection.Version}'.");
        }
    }

    private static (int Result, IntPtr Pointer) GetPointer<THost>(THost host, VirtualBoxHostUpdateAgentKind kind, HostAgentGetter<THost> getter)
    {
        var result = getter(host, kind, out var pointer);
        return (result, pointer);
    }

    private static int GetAgent(VirtualBox.Interop.V7_0_6.IHost host, VirtualBoxHostUpdateAgentKind kind, out IntPtr pointer)
    {
        switch (kind) { case VirtualBoxHostUpdateAgentKind.Host: return host.UpdateHost(out pointer); case VirtualBoxHostUpdateAgentKind.ExtensionPack: return host.UpdateExtPack(out pointer); default: return host.UpdateGuestAdditions(out pointer); }
    }
    private static int GetAgent(VirtualBox.Interop.V7_1_8.IHost host, VirtualBoxHostUpdateAgentKind kind, out IntPtr pointer)
    {
        switch (kind) { case VirtualBoxHostUpdateAgentKind.Host: return host.UpdateHost(out pointer); case VirtualBoxHostUpdateAgentKind.ExtensionPack: return host.UpdateExtPack(out pointer); default: return host.UpdateGuestAdditions(out pointer); }
    }
    private static int GetAgent(VirtualBox.Interop.V7_2_24.IHost host, VirtualBoxHostUpdateAgentKind kind, out IntPtr pointer)
    {
        switch (kind) { case VirtualBoxHostUpdateAgentKind.Host: return host.UpdateHost(out pointer); case VirtualBoxHostUpdateAgentKind.ExtensionPack: return host.UpdateExtPack(out pointer); default: return host.UpdateGuestAdditions(out pointer); }
    }

    private static VirtualBoxUpdateAgentInfo ReadAgent<TAgent>(VirtualBoxHostUpdateAgentKind kind, (int Result, IntPtr Pointer) response, Func<TAgent, VirtualBoxUpdateAgentInfo> snapshot) where TAgent : class
    {
        if (response.Result == E_NOTIMPL)
        {
            if (response.Pointer != IntPtr.Zero) Marshal.Release(response.Pointer);
            throw new NotSupportedException($"The {kind} update agent is not implemented by this VirtualBox runtime.");
        }
        if (response.Result < 0) { if (response.Pointer != IntPtr.Zero) Marshal.Release(response.Pointer); HResult.ThrowIfFailed(response.Result, "IHost.UpdateAgent"); }
        if (response.Pointer == IntPtr.Zero) throw new InvalidOperationException("IHost returned a null update-agent interface.");
        var agent = ComObjectMarshaller.FromOwnedIUnknown<TAgent>(response.Pointer);
        try { return snapshot(agent); } finally { ComObjectMarshaller.Release(agent); }
    }

    private static string ReadBstr<TAgent>(TAgent agent, ValueReader<TAgent, IntPtr> reader, string operation)
    {
        var result = reader(agent, out var pointer);
        if (result < 0) { if (pointer != IntPtr.Zero) BStrHandle.FromOwned(pointer).Dispose(); HResult.ThrowIfFailed(result, operation); }
        using var value = BStrHandle.FromOwned(pointer);
        return value.ToManagedString();
    }
    private static TValue ReadValue<TAgent, TValue>(TAgent agent, ValueReader<TAgent, TValue> reader, string operation)
    {
        HResult.ThrowIfFailed(reader(agent, out var value), operation);
        return value;
    }
    private static IReadOnlyList<string> ReadBstrArray<TAgent>(TAgent agent, ValueReader<TAgent, IntPtr> reader, string operation)
    {
        var result = reader(agent, out var pointer);
        if (result < 0) { if (pointer != IntPtr.Zero) ComSafeArrayHandle.FromOwned(pointer).Dispose(); HResult.ThrowIfFailed(result, operation); }
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        return ComSafeArrayMarshaller.ReadBstrArray(array);
    }

    private static IReadOnlyList<VirtualBoxUpdateChannel> ReadChannelArray<TAgent>(TAgent agent, ValueReader<TAgent, IntPtr> reader, string operation)
    {
        var result = reader(agent, out var pointer);
        if (result < 0) { if (pointer != IntPtr.Zero) ComSafeArrayHandle.FromOwned(pointer).Dispose(); HResult.ThrowIfFailed(result, operation); }
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        return ComSafeArrayMarshaller.ReadInt32Array(array).Select(value => (VirtualBoxUpdateChannel)value).ToArray();
    }

    private static VirtualBoxUpdateAgentInfo Snapshot(VirtualBox.Interop.V7_0_6.IUpdateAgent a) => new VirtualBoxUpdateAgentInfo(

        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.Name(out v), "IUpdateAgent.Name"),
        ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out uint v) => x.Order(out v), "IUpdateAgent.Order"),
        ReadBstrArray(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.DependsOn(out v), "IUpdateAgent.DependsOn"),
        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.Version(out v), "IUpdateAgent.Version"),
        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.DownloadUrl(out v), "IUpdateAgent.DownloadUrl"),
        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.WebUrl(out v), "IUpdateAgent.WebUrl"),
        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.ReleaseNotes(out v), "IUpdateAgent.ReleaseNotes"),
        ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out int v) => x.Enabled(out v), "IUpdateAgent.Enabled") != 0,
        ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out int v) => x.Hidden(out v), "IUpdateAgent.Hidden") != 0,
        (VirtualBoxUpdateState)ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out VirtualBox.Interop.V7_0_6.UpdateState v) => x.State(out v), "IUpdateAgent.State"),
        ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out uint v) => x.CheckFrequency(out v), "IUpdateAgent.CheckFrequency"),
        (VirtualBoxUpdateChannel)ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out VirtualBox.Interop.V7_0_6.UpdateChannel v) => x.Channel(out v), "IUpdateAgent.Channel"),
        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.RepositoryURL(out v), "IUpdateAgent.RepositoryURL"),
        ReadBstr(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.LastCheckDate(out v), "IUpdateAgent.LastCheckDate"),
        ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out uint v) => x.CheckCount(out v), "IUpdateAgent.CheckCount"),
        ReadValue(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out int v) => x.IsCheckNeeded(out v), "IUpdateAgent.IsCheckNeeded") != 0,
        ReadChannelArray(a, (VirtualBox.Interop.V7_0_6.IUpdateAgent x, out IntPtr v) => x.SupportedChannels(out v), "IUpdateAgent.SupportedChannels"));

    private static VirtualBoxUpdateAgentInfo Snapshot(VirtualBox.Interop.V7_1_8.IUpdateAgent a) => new VirtualBoxUpdateAgentInfo(

        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.Name(out v), "IUpdateAgent.Name"),
        ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out uint v) => x.Order(out v), "IUpdateAgent.Order"),
        ReadBstrArray(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.DependsOn(out v), "IUpdateAgent.DependsOn"),
        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.Version(out v), "IUpdateAgent.Version"),
        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.DownloadUrl(out v), "IUpdateAgent.DownloadUrl"),
        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.WebUrl(out v), "IUpdateAgent.WebUrl"),
        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.ReleaseNotes(out v), "IUpdateAgent.ReleaseNotes"),
        ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out int v) => x.Enabled(out v), "IUpdateAgent.Enabled") != 0,
        ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out int v) => x.Hidden(out v), "IUpdateAgent.Hidden") != 0,
        (VirtualBoxUpdateState)ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out VirtualBox.Interop.V7_1_8.UpdateState v) => x.State(out v), "IUpdateAgent.State"),
        ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out uint v) => x.CheckFrequency(out v), "IUpdateAgent.CheckFrequency"),
        (VirtualBoxUpdateChannel)ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out VirtualBox.Interop.V7_1_8.UpdateChannel v) => x.Channel(out v), "IUpdateAgent.Channel"),
        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.RepositoryURL(out v), "IUpdateAgent.RepositoryURL"),
        ReadBstr(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.LastCheckDate(out v), "IUpdateAgent.LastCheckDate"),
        ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out uint v) => x.CheckCount(out v), "IUpdateAgent.CheckCount"),
        ReadValue(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out int v) => x.IsCheckNeeded(out v), "IUpdateAgent.IsCheckNeeded") != 0,
        ReadChannelArray(a, (VirtualBox.Interop.V7_1_8.IUpdateAgent x, out IntPtr v) => x.SupportedChannels(out v), "IUpdateAgent.SupportedChannels"));

    private static VirtualBoxUpdateAgentInfo Snapshot(VirtualBox.Interop.V7_2_24.IUpdateAgent a) => new VirtualBoxUpdateAgentInfo(

        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.Name(out v), "IUpdateAgent.Name"),
        ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out uint v) => x.Order(out v), "IUpdateAgent.Order"),
        ReadBstrArray(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.DependsOn(out v), "IUpdateAgent.DependsOn"),
        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.Version(out v), "IUpdateAgent.Version"),
        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.DownloadUrl(out v), "IUpdateAgent.DownloadUrl"),
        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.WebUrl(out v), "IUpdateAgent.WebUrl"),
        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.ReleaseNotes(out v), "IUpdateAgent.ReleaseNotes"),
        ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out int v) => x.Enabled(out v), "IUpdateAgent.Enabled") != 0,
        ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out int v) => x.Hidden(out v), "IUpdateAgent.Hidden") != 0,
        (VirtualBoxUpdateState)ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out VirtualBox.Interop.V7_2_24.UpdateState v) => x.State(out v), "IUpdateAgent.State"),
        ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out uint v) => x.CheckFrequency(out v), "IUpdateAgent.CheckFrequency"),
        (VirtualBoxUpdateChannel)ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out VirtualBox.Interop.V7_2_24.UpdateChannel v) => x.Channel(out v), "IUpdateAgent.Channel"),
        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.RepositoryURL(out v), "IUpdateAgent.RepositoryURL"),
        ReadBstr(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.LastCheckDate(out v), "IUpdateAgent.LastCheckDate"),
        ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out uint v) => x.CheckCount(out v), "IUpdateAgent.CheckCount"),
        ReadValue(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out int v) => x.IsCheckNeeded(out v), "IUpdateAgent.IsCheckNeeded") != 0,
        ReadChannelArray(a, (VirtualBox.Interop.V7_2_24.IUpdateAgent x, out IntPtr v) => x.SupportedChannels(out v), "IUpdateAgent.SupportedChannels"));

}

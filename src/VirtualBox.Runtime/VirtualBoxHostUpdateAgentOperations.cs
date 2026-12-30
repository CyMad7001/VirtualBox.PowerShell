using System;
using System.Runtime.InteropServices;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public static partial class VirtualBoxHostUpdateAgentExtensions
{
    private static TResult WithHostAgent<TResult>(
        VirtualBoxConnection connection,
        VirtualBoxHostUpdateAgentKind kind,
        Func<VirtualBox.Interop.V7_0_6.IUpdateAgent, TResult> on70,
        Func<VirtualBox.Interop.V7_1_8.IUpdateAgent, TResult> on71,
        Func<VirtualBox.Interop.V7_2_24.IUpdateAgent, TResult> on72)
    {
        if (connection is null) throw new ArgumentNullException(nameof(connection));
        if (!Enum.IsDefined(typeof(VirtualBoxHostUpdateAgentKind), kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Version.TryParse(connection.Version, out var version) || version.Major != 7 || version.Minor > 2)
            throw new NotSupportedException($"Host update agents are not supported by VirtualBox version '{connection.Version}'.");

        switch (version.Minor)
        {
            case 0:
                using (var host = connection.GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return InvokeAgent(kind, GetPointer(host.Value, kind, (VirtualBox.Interop.V7_0_6.IHost h, VirtualBoxHostUpdateAgentKind k, out IntPtr p) => GetAgent(h, k, out p)), on70);
            case 1:
                using (var host = connection.GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return InvokeAgent(kind, GetPointer(host.Value, kind, (VirtualBox.Interop.V7_1_8.IHost h, VirtualBoxHostUpdateAgentKind k, out IntPtr p) => GetAgent(h, k, out p)), on71);
            case 2:
                using (var host = connection.GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return InvokeAgent(kind, GetPointer(host.Value, kind, (VirtualBox.Interop.V7_2_24.IHost h, VirtualBoxHostUpdateAgentKind k, out IntPtr p) => GetAgent(h, k, out p)), on72);
            default:
                throw new NotSupportedException($"Host update agents are not supported by VirtualBox version '{connection.Version}'.");
        }
    }

    private static TResult InvokeAgent<TAgent, TResult>(VirtualBoxHostUpdateAgentKind kind, (int Result, IntPtr Pointer) response, Func<TAgent, TResult> action) where TAgent : class
    {
        if (response.Result == E_NOTIMPL)
        {
            if (response.Pointer != IntPtr.Zero) Marshal.Release(response.Pointer);
            throw new NotSupportedException($"The {kind} update agent is not implemented by this VirtualBox runtime.");
        }
        if (response.Result < 0)
        {
            if (response.Pointer != IntPtr.Zero) Marshal.Release(response.Pointer);
            HResult.ThrowIfFailed(response.Result, "IHost.UpdateAgent");
        }
        if (response.Pointer == IntPtr.Zero) throw new InvalidOperationException($"IHost returned a null {kind} update-agent interface.");
        var agent = ComObjectMarshaller.FromOwnedIUnknown<TAgent>(response.Pointer);
        try { return action(agent); }
        finally { ComObjectMarshaller.Release(agent); }
    }

    private static VirtualBoxProgress WrapUpdateProgress(int result, IntPtr pointer, string operation)
    {
        if (result < 0)
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, operation);
        }
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"{operation} returned a null progress interface.");
        var progress = ComObjectMarshaller.FromOwnedIUnknown<VirtualBox.Interop.V7_2_24.IProgress>(pointer);
        return new VirtualBoxProgress(progress);
    }

    /// <summary>Starts an update check and returns its independently owned progress object.</summary>
    public static VirtualBoxProgress CheckForHostUpdates(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind)
        => WithHostAgent(connection, kind,
            agent => { var result = agent.CheckFor(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.CheckFor"); },
            agent => { var result = agent.CheckFor(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.CheckFor"); },
            agent => { var result = agent.CheckFor(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.CheckFor"); });

    /// <summary>Downloads available updates and returns the operation progress object.</summary>
    public static VirtualBoxProgress DownloadHostUpdates(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind)
        => WithHostAgent(connection, kind,
            agent => { var result = agent.Download(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.Download"); },
            agent => { var result = agent.Download(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.Download"); },
            agent => { var result = agent.Download(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.Download"); });

    /// <summary>Installs downloaded updates and returns the operation progress object.</summary>
    public static VirtualBoxProgress InstallHostUpdates(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind)
        => WithHostAgent(connection, kind,
            agent => { var result = agent.Install(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.Install"); },
            agent => { var result = agent.Install(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.Install"); },
            agent => { var result = agent.Install(out var pointer); return WrapUpdateProgress(result, pointer, "IUpdateAgent.Install"); });

    /// <summary>Sets whether the selected update agent is enabled.</summary>
    public static void SetHostUpdateAgentEnabled(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind, bool enabled)
        => _ = WithHostAgent(connection, kind,
            agent => { HResult.ThrowIfFailed(agent.Enabled(enabled ? 1 : 0), "IUpdateAgent.Enabled"); return true; },
            agent => { HResult.ThrowIfFailed(agent.Enabled(enabled ? 1 : 0), "IUpdateAgent.Enabled"); return true; },
            agent => { HResult.ThrowIfFailed(agent.Enabled(enabled ? 1 : 0), "IUpdateAgent.Enabled"); return true; });

    /// <summary>Sets the selected update agent's check frequency in seconds.</summary>
    public static void SetHostUpdateAgentCheckFrequency(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind, uint checkFrequency)
        => _ = WithHostAgent(connection, kind,
            agent => { HResult.ThrowIfFailed(agent.CheckFrequency(checkFrequency), "IUpdateAgent.CheckFrequency"); return true; },
            agent => { HResult.ThrowIfFailed(agent.CheckFrequency(checkFrequency), "IUpdateAgent.CheckFrequency"); return true; },
            agent => { HResult.ThrowIfFailed(agent.CheckFrequency(checkFrequency), "IUpdateAgent.CheckFrequency"); return true; });

    /// <summary>Sets the update channel for the selected update agent.</summary>
    public static void SetHostUpdateAgentChannel(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind, VirtualBoxUpdateChannel channel)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxUpdateChannel), channel)) throw new ArgumentOutOfRangeException(nameof(channel));
        _ = WithHostAgent(connection, kind,
            agent => { HResult.ThrowIfFailed(agent.Channel((VirtualBox.Interop.V7_0_6.UpdateChannel)channel), "IUpdateAgent.Channel"); return true; },
            agent => { HResult.ThrowIfFailed(agent.Channel((VirtualBox.Interop.V7_1_8.UpdateChannel)channel), "IUpdateAgent.Channel"); return true; },
            agent => { HResult.ThrowIfFailed(agent.Channel((VirtualBox.Interop.V7_2_24.UpdateChannel)channel), "IUpdateAgent.Channel"); return true; });
    }

    /// <summary>Sets the repository URL for the selected update agent.</summary>
    public static void SetHostUpdateAgentRepositoryUrl(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind, string repositoryUrl)
    {
        if (repositoryUrl is null) throw new ArgumentNullException(nameof(repositoryUrl));
        if (!Uri.TryCreate(repositoryUrl, UriKind.Absolute, out var parsedRepositoryUrl) || !string.Equals(parsedRepositoryUrl.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The update repository URL must be an absolute HTTPS URL.", nameof(repositoryUrl));
        var pointer = Marshal.StringToBSTR(repositoryUrl);
        try
        {
            _ = WithHostAgent(connection, kind,
                agent => { HResult.ThrowIfFailed(agent.RepositoryURL(pointer), "IUpdateAgent.RepositoryURL"); return true; },
                agent => { HResult.ThrowIfFailed(agent.RepositoryURL(pointer), "IUpdateAgent.RepositoryURL"); return true; },
                agent => { HResult.ThrowIfFailed(agent.RepositoryURL(pointer), "IUpdateAgent.RepositoryURL"); return true; });
        }
        finally { Marshal.FreeBSTR(pointer); }
    }

    /// <summary>Rolls back the selected update agent synchronously.</summary>
    public static void RollbackHostUpdates(this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind)
    {
        _ = WithHostAgent(connection, kind,
            agent => { HResult.ThrowIfFailed(agent.Rollback(), "IUpdateAgent.Rollback"); return true; },
            agent => { HResult.ThrowIfFailed(agent.Rollback(), "IUpdateAgent.Rollback"); return true; },
            agent => { HResult.ThrowIfFailed(agent.Rollback(), "IUpdateAgent.Rollback"); return true; });
    }
}

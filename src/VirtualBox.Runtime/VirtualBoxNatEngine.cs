using System;
using System.Collections.Generic;
using System.Linq;

namespace VirtualBox.Runtime;

/// <summary>Protocol used by a NAT port-forwarding rule.</summary>
public enum VirtualBoxNatProtocol
{
    Udp = 0,
    Tcp = 1
}

/// <summary>Bit flags controlling NAT alias behavior.</summary>
[Flags]
public enum VirtualBoxNatAliasMode : uint
{
    None = 0,
    Log = 0x1,
    ProxyOnly = 0x2,
    UseSamePorts = 0x4
}

/// <summary>Socket and TCP window settings for a NAT engine.</summary>
public sealed class VirtualBoxNatNetworkSettings
{
    public uint Mtu { get; set; }
    public uint SocketSend { get; set; }
    public uint SocketReceive { get; set; }
    public uint TcpWindowSend { get; set; }
    public uint TcpWindowReceive { get; set; }
}

/// <summary>A structured NAT port-forwarding rule.</summary>
public sealed class VirtualBoxNatRedirect
{
    public VirtualBoxNatRedirect(
        string name,
        VirtualBoxNatProtocol protocol,
        string? hostIP,
        ushort hostPort,
        string? guestIP,
        ushort guestPort)
    {
        if (name is null) throw new ArgumentNullException(nameof(name));
        if (!Enum.IsDefined(typeof(VirtualBoxNatProtocol), protocol))
            throw new ArgumentOutOfRangeException(nameof(protocol), protocol, "Unknown NAT forwarding protocol.");

        Name = name;
        Protocol = protocol;
        HostIP = hostIP ?? string.Empty;
        HostPort = hostPort;
        GuestIP = guestIP ?? string.Empty;
        GuestPort = guestPort;
    }

    /// <summary>An empty name asks VirtualBox to generate a rule name.</summary>
    public string Name { get; }
    public VirtualBoxNatProtocol Protocol { get; }
    public string HostIP { get; }
    public ushort HostPort { get; }
    public string GuestIP { get; }
    public ushort GuestPort { get; }
}

/// <summary>Snapshot of an adapter's INATEngine properties and port-forwarding rules.</summary>
public sealed class VirtualBoxNatEngine
{
    internal VirtualBoxNatEngine(
        string network,
        string hostIP,
        string tftpPrefix,
        string tftpBootFile,
        string tftpNextServer,
        VirtualBoxNatAliasMode aliasMode,
        bool dnsPassDomain,
        bool dnsProxy,
        bool dnsUseHostResolver,
        IReadOnlyList<string> redirects,
        VirtualBoxNatNetworkSettings networkSettings,
        bool? localhostReachable,
        bool? forwardBroadcast,
        bool? enableTFTP,
        uint? natMRU,
        bool? ipv6Enabled,
        string? ipv6Prefix)
    {
        Network = network;
        HostIP = hostIP;
        TFTPPrefix = tftpPrefix;
        TFTPBootFile = tftpBootFile;
        TFTPNextServer = tftpNextServer;
        AliasMode = aliasMode;
        DNSPassDomain = dnsPassDomain;
        DNSProxy = dnsProxy;
        DNSUseHostResolver = dnsUseHostResolver;
        Redirects = redirects.ToArray();
        NetworkSettings = networkSettings;
        LocalhostReachable = localhostReachable;
        ForwardBroadcast = forwardBroadcast;
        EnableTFTP = enableTFTP;
        NatMRU = natMRU;
        IPv6Enabled = ipv6Enabled;
        IPv6Prefix = ipv6Prefix;
    }

    public string Network { get; }
    public string HostIP { get; }
    public string TFTPPrefix { get; }
    public string TFTPBootFile { get; }
    public string TFTPNextServer { get; }
    public VirtualBoxNatAliasMode AliasMode { get; }
    public bool DNSPassDomain { get; }
    public bool DNSProxy { get; }
    public bool DNSUseHostResolver { get; }

    /// <summary>
    /// Raw XIDL Redirects entries: "name,protocol id,host ip,host port,guest ip,guest port".
    /// Use AddNetworkAdapterNatRedirect and RemoveNetworkAdapterNatRedirect to modify rules.
    /// </summary>
    public IReadOnlyList<string> Redirects { get; }

    public VirtualBoxNatNetworkSettings NetworkSettings { get; }

    /// <summary>Available from VirtualBox 7.0; null on older API families.</summary>
    public bool? LocalhostReachable { get; }

    /// <summary>Available from VirtualBox 7.1; null on older API families.</summary>
    public bool? ForwardBroadcast { get; }

    /// <summary>Available from VirtualBox 7.2; null on older API families.</summary>
    public bool? EnableTFTP { get; }

    /// <summary>Available from VirtualBox 7.2; null on older API families.</summary>
    public uint? NatMRU { get; }

    /// <summary>Available from VirtualBox 7.2; null on older API families.</summary>
    public bool? IPv6Enabled { get; }

    /// <summary>Available from VirtualBox 7.2; null on older API families.</summary>
    public string? IPv6Prefix { get; }
}

/// <summary>
/// Partial update for an INATEngine. Null values are left unchanged. Properties introduced
/// in later VirtualBox releases are rejected explicitly when used with an older release.
/// </summary>
public sealed class VirtualBoxNatEngineConfiguration
{
    public string? Network { get; set; }
    public string? HostIP { get; set; }
    public string? TFTPPrefix { get; set; }
    public string? TFTPBootFile { get; set; }
    public string? TFTPNextServer { get; set; }
    public VirtualBoxNatAliasMode? AliasMode { get; set; }
    public bool? DNSPassDomain { get; set; }
    public bool? DNSProxy { get; set; }
    public bool? DNSUseHostResolver { get; set; }
    public VirtualBoxNatNetworkSettings? NetworkSettings { get; set; }
    public bool? LocalhostReachable { get; set; }
    public bool? ForwardBroadcast { get; set; }
    public bool? EnableTFTP { get; set; }
    public uint? NatMRU { get; set; }
    public bool? IPv6Enabled { get; set; }
    public string? IPv6Prefix { get; set; }

    internal bool HasChanges =>
        Network is not null ||
        HostIP is not null ||
        TFTPPrefix is not null ||
        TFTPBootFile is not null ||
        TFTPNextServer is not null ||
        AliasMode.HasValue ||
        DNSPassDomain.HasValue ||
        DNSProxy.HasValue ||
        DNSUseHostResolver.HasValue ||
        NetworkSettings is not null ||
        LocalhostReachable.HasValue ||
        ForwardBroadcast.HasValue ||
        EnableTFTP.HasValue ||
        NatMRU.HasValue ||
        IPv6Enabled.HasValue ||
        IPv6Prefix is not null;
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of a VirtualBox NAT-network port-forwarding rule.</summary>
public sealed class VirtualBoxNatPortForwardRule
{
    public VirtualBoxNatPortForwardRule(string name, VirtualBoxNatProtocol protocol, bool ipv6,
        string hostIP, ushort hostPort, string guestIP, ushort guestPort, string rawRule)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A NAT port-forward rule name is required.", nameof(name));
        if (!Enum.IsDefined(typeof(VirtualBoxNatProtocol), protocol)) throw new ArgumentOutOfRangeException(nameof(protocol));
        Name = name;
        Protocol = protocol;
        IPv6 = ipv6;
        HostIP = hostIP ?? string.Empty;
        HostPort = hostPort;
        GuestIP = guestIP ?? string.Empty;
        GuestPort = guestPort;
        RawRule = rawRule ?? string.Empty;
    }

    public string Name { get; }
    public VirtualBoxNatProtocol Protocol { get; }
    public bool IPv6 { get; }
    public string HostIP { get; }
    public ushort HostPort { get; }
    public string GuestIP { get; }
    public ushort GuestPort { get; }
    /// <summary>The original VirtualBox rule representation, retained for diagnostics.</summary>
    public string RawRule { get; }

    /// <summary>Parses the documented VirtualBox rule format: name:protocol:[host IP]:host port:[guest IP]:guest port.</summary>
    public static VirtualBoxNatPortForwardRule Parse(string value, bool ipv6)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        var fields = SplitFields(value);
        if (fields.Count != 6) throw new FormatException($"Invalid VirtualBox NAT port-forward rule '{value}': expected six fields.");
        if (string.IsNullOrWhiteSpace(fields[0])) throw new FormatException("The NAT port-forward rule name is empty.");
        var protocol = fields[1].Trim().ToLowerInvariant() switch
        {
            "udp" or "0" => VirtualBoxNatProtocol.Udp,
            "tcp" or "1" => VirtualBoxNatProtocol.Tcp,
            _ => throw new FormatException($"Unknown NAT port-forward protocol '{fields[1]}'.")
        };
        if (!ushort.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var hostPort))
            throw new FormatException($"Invalid NAT host port '{fields[3]}'.");
        if (!ushort.TryParse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture, out var guestPort))
            throw new FormatException($"Invalid NAT guest port '{fields[5]}'.");
        return new VirtualBoxNatPortForwardRule(fields[0], protocol, ipv6, UnwrapAddress(fields[2]),
            hostPort, UnwrapAddress(fields[4]), guestPort, value);
    }

    private static List<string> SplitFields(string value)
    {
        var fields = new List<string>(6);
        var current = new StringBuilder();
        var bracketDepth = 0;
        foreach (var character in value)
        {
            if (character == '[') bracketDepth++;
            else if (character == ']')
            {
                bracketDepth--;
                if (bracketDepth < 0) throw new FormatException("Unbalanced brackets in NAT port-forward rule.");
            }
            if (character == ':' && bracketDepth == 0)
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else current.Append(character);
        }
        if (bracketDepth != 0) throw new FormatException("Unbalanced brackets in NAT port-forward rule.");
        fields.Add(current.ToString());
        return fields;
    }

    private static string UnwrapAddress(string value)
    {
        value = value.Trim();
        return value.Length >= 2 && value[0] == '[' && value[value.Length - 1] == ']'
            ? value.Substring(1, value.Length - 2)
            : value;
    }
}

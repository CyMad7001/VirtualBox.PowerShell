using System;
using System.Text.RegularExpressions;

namespace VirtualBox.Runtime;

/// <summary>Identifies the versioned VirtualBox COM contract used by an installed server.</summary>
public sealed class VirtualBoxReleaseProfile
{
    private static readonly Regex VersionPattern = new Regex(
        @"^(?<major>\d+)\.(?<minor>\d+)\.(?<patch>\d+)(?:r(?<revision>\d+))?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private VirtualBoxReleaseProfile(string version, int major, int minor, int patch, string interopNamespace, Guid virtualBoxInterfaceId)
    {
        Version = version;
        Major = major;
        Minor = minor;
        Patch = patch;
        InteropNamespace = interopNamespace;
        VirtualBoxInterfaceId = virtualBoxInterfaceId;
    }

    public string Version { get; }
    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }
    public string InteropNamespace { get; }
    public Guid VirtualBoxInterfaceId { get; }

    public static VirtualBoxReleaseProfile Resolve(string version)
    {
        if (string.IsNullOrWhiteSpace(version)) throw new ArgumentException("A VirtualBox version is required.", nameof(version));
        var match = VersionPattern.Match(version.Trim());
        if (!match.Success || !int.TryParse(match.Groups["major"].Value, out var major) ||
            !int.TryParse(match.Groups["minor"].Value, out var minor) || !int.TryParse(match.Groups["patch"].Value, out var patch))
            throw new FormatException($"'{version}' is not a valid VirtualBox version string.");

        var family = major.ToString() + "." + minor.ToString();
        var interopNamespace = family switch
        {
            "6.1" => "VirtualBox.Interop.V6_1_4",
            "7.0" => "VirtualBox.Interop.V7_0_6",
            "7.1" => "VirtualBox.Interop.V7_1_8",
            "7.2" => "VirtualBox.Interop.V7_2_24",
            _ => throw new NotSupportedException($"VirtualBox {family} has no pinned COM interop profile. Supported API families: 6.1, 7.0, 7.1 and 7.2.")
        };

        var interfaceId = family switch
        {
            "6.1" => Guid.Parse("d0a0163f-e254-4e5b-a1f2-011cf991c38d"),
            "7.0" => Guid.Parse("7682d5eb-f00e-44f1-8ca2-99d08b1cd607"),
            "7.1" => Guid.Parse("d644ad1e-c501-4fc7-9ab6-aa6d763bc540"),
            "7.2" => Guid.Parse("2ce10519-3c09-45d8-a12d-e887786146b7"),
            _ => throw new NotSupportedException($"VirtualBox {family} is not supported.")
        };

        return new VirtualBoxReleaseProfile(match.Value, major, minor, patch, interopNamespace, interfaceId);
    }

    public override string ToString() => Version;
}

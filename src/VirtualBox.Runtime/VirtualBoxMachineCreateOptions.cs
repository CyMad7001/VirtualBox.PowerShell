using System;
using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>CPU architecture requested when creating a virtual machine.</summary>
public enum VirtualBoxPlatformArchitecture
{
    /// <summary>Use the host's architecture where the API requires an explicit platform.</summary>
    Host = 0,
    X86 = 1,
    ARM = 2
}

/// <summary>Release-neutral options for creating an unregistered VirtualBox machine.</summary>
/// <remarks>Encrypted machine creation is not yet supported. Register the returned machine separately with VirtualBoxConnection.RegisterMachine.</remarks>
public sealed class VirtualBoxMachineCreateOptions
{
    public VirtualBoxMachineCreateOptions(
        string name,
        string osTypeId,
        string? settingsFile = null,
        IEnumerable<string>? groups = null,
        string? flags = null,
        VirtualBoxPlatformArchitecture platformArchitecture = VirtualBoxPlatformArchitecture.Host)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A machine name is required.", nameof(name));
        if (string.IsNullOrWhiteSpace(osTypeId)) throw new ArgumentException("An operating-system type identifier is required.", nameof(osTypeId));
        if (!Enum.IsDefined(typeof(VirtualBoxPlatformArchitecture), platformArchitecture))
            throw new ArgumentOutOfRangeException(nameof(platformArchitecture), platformArchitecture, "Unknown platform architecture.");
        var groupValues = new List<string>();
        if (groups is not null)
        {
            foreach (var group in groups)
            {
                if (group is null) throw new ArgumentException("Machine group paths cannot contain null values.", nameof(groups));
                groupValues.Add(group);
            }
        }
        Name = name;
        OSTypeId = osTypeId;
        SettingsFile = settingsFile;
        Groups = groupValues.AsReadOnly();
        Flags = flags ?? string.Empty;
        PlatformArchitecture = platformArchitecture;
    }

    public string Name { get; }
    public string OSTypeId { get; }
    public string? SettingsFile { get; }
    public IReadOnlyList<string> Groups { get; }
    public string Flags { get; }
    public VirtualBoxPlatformArchitecture PlatformArchitecture { get; }
}

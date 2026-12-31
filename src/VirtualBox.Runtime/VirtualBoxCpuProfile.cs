using System;

namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of a CPU profile exposed by the VirtualBox Main API.</summary>
public sealed class VirtualBoxCpuProfile
{
    public VirtualBoxCpuProfile(string name, string fullName, VirtualBoxCpuArchitecture architecture)
    {
        Name = name ?? throw new ArgumentNullException(nameof(name));
        FullName = fullName ?? throw new ArgumentNullException(nameof(fullName));
        Architecture = architecture;
    }

    public string Name { get; }
    public string FullName { get; }
    public VirtualBoxCpuArchitecture Architecture { get; }
}

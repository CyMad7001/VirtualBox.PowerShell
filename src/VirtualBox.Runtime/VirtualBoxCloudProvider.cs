using System;
using System.Collections.Generic;
using System.Linq;

namespace VirtualBox.Runtime;

/// <summary>Immutable metadata and capabilities for a VirtualBox cloud provider.</summary>
public sealed class VirtualBoxCloudProvider
{
    public VirtualBoxCloudProvider(string id, string name, string shortName,
        IReadOnlyList<string> profileNames, IReadOnlyList<string> supportedPropertyNames)
    {
        Id = id ?? string.Empty;
        Name = name ?? string.Empty;
        ShortName = shortName ?? string.Empty;
        ProfileNames = Array.AsReadOnly((profileNames ?? Array.Empty<string>()).ToArray());
        SupportedPropertyNames = Array.AsReadOnly((supportedPropertyNames ?? Array.Empty<string>()).ToArray());
    }

    public string Id { get; }
    public string Name { get; }
    public string ShortName { get; }
    public IReadOnlyList<string> ProfileNames { get; }
    public IReadOnlyList<string> SupportedPropertyNames { get; }
}

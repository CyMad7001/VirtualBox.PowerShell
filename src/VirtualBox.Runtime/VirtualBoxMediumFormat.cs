using System;
using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>An immutable snapshot describing a disk image format supported by VirtualBox.</summary>
public sealed class VirtualBoxMediumFormat
{
    internal VirtualBoxMediumFormat(string id, string name, IReadOnlyList<string> capabilities)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Name = name ?? throw new ArgumentNullException(nameof(name));
        if (capabilities is null) throw new ArgumentNullException(nameof(capabilities));
        Capabilities = new List<string>(capabilities).AsReadOnly();
    }

    /// <summary>Stable identifier of the medium format (for example, VDI or VMDK).</summary>
    public string Id { get; }

    /// <summary>Display name of the medium format.</summary>
    public string Name { get; }

    /// <summary>Capabilities advertised by the format, represented by their raw release enum names.</summary>
    public IReadOnlyList<string> Capabilities { get; }
}

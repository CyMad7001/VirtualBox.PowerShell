using System;

namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of the guest filesystem containing a queried path.</summary>
public sealed class VirtualBoxGuestFileSystemInformation
{
    public long FreeSize { get; }
    public long TotalSize { get; }
    public uint BlockSize { get; }
    public uint SectorSize { get; }
    public uint SerialNumber { get; }
    public bool IsRemote { get; }
    public bool IsCaseSensitive { get; }
    public bool IsReadOnly { get; }
    public bool IsCompressed { get; }
    public bool SupportsFileCompression { get; }
    public uint MaxComponent { get; }
    public string FileSystemType { get; }
    public string Label { get; }
    public string MountPoint { get; }

    public VirtualBoxGuestFileSystemInformation(long freeSize, long totalSize, uint blockSize, uint sectorSize,
        uint serialNumber, bool isRemote, bool isCaseSensitive, bool isReadOnly, bool isCompressed,
        bool supportsFileCompression, uint maxComponent, string fileSystemType, string label, string mountPoint)
    {
        FreeSize = freeSize;
        TotalSize = totalSize;
        BlockSize = blockSize;
        SectorSize = sectorSize;
        SerialNumber = serialNumber;
        IsRemote = isRemote;
        IsCaseSensitive = isCaseSensitive;
        IsReadOnly = isReadOnly;
        IsCompressed = isCompressed;
        SupportsFileCompression = supportsFileCompression;
        MaxComponent = maxComponent;
        FileSystemType = fileSystemType ?? throw new ArgumentNullException(nameof(fileSystemType));
        Label = label ?? throw new ArgumentNullException(nameof(label));
        MountPoint = mountPoint ?? throw new ArgumentNullException(nameof(mountPoint));
    }
}

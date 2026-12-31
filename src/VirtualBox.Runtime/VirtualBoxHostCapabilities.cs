namespace VirtualBox.Runtime;

/// <summary>Processor capabilities understood by the VirtualBox host API.</summary>
public enum VirtualBoxProcessorFeature
{
    HWVirtEx = 0,
    PAE = 1,
    LongMode = 2,
    NestedPaging = 3,
    UnrestrictedGuest = 4,
    NestedHWVirt = 5,
    /// <summary>Available from VirtualBox 7.0.6; not defined by the 6.1.4 contract.</summary>
    VirtVmsaveVmload = 6
}

/// <summary>Platform architecture returned by IHost.Architecture in VirtualBox 7.1.8 and later.</summary>
public enum VirtualBoxHostPlatformArchitecture
{
    None = 0,
    X86 = 1,
    ARM = 2
}

/// <summary>CPU architectures used by CPU profile queries (7.0.6+) and host execution-engine queries (7.1.8+).</summary>
public enum VirtualBoxCpuArchitecture
{
    Any = 0,
    X86 = 1,
    AMD64 = 2,
    ARMv8_32 = 3,
    ARMv8_64 = 4
}

/// <summary>Execution engines exposed by VirtualBox 7.1.8 and later.</summary>
public enum VirtualBoxVmExecutionEngine
{
    NotSet = 0,
    Default = 1,
    HwVirt = 2,
    NativeApi = 3,
    Interpreter = 4,
    Recompiler = 5
}

/// <summary>Register values returned for a host processor CPUID leaf.</summary>
public sealed class VirtualBoxHostCpuIdLeaf
{
    public VirtualBoxHostCpuIdLeaf(uint cpuId, uint leaf, uint subLeaf, uint eax, uint ebx, uint ecx, uint edx)
    {
        CpuId = cpuId;
        Leaf = leaf;
        SubLeaf = subLeaf;
        Eax = eax;
        Ebx = ebx;
        Ecx = ecx;
        Edx = edx;
    }

    public uint CpuId { get; }
    public uint Leaf { get; }
    public uint SubLeaf { get; }
    public uint Eax { get; }
    public uint Ebx { get; }
    public uint Ecx { get; }
    public uint Edx { get; }
}

using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class OptionalComPropertyReaderTests
{
    private const int ENotImpl = unchecked((int)0x80004001);
    private const int EFail = unchecked((int)0x80004005);

    [Fact]
    public void ReadOptionalInt64_ReturnsNullForNotImplemented()
    {
        Assert.Null(MachineRuntimeOperations.ReadOptionalInt64(() => (ENotImpl, 0L), "ISystemProperties.FreeDiskSpaceWarning"));
    }

    [Fact]
    public void ReadOptionalInt64_PreservesImplementedValue()
    {
        Assert.Equal(4096L, MachineRuntimeOperations.ReadOptionalInt64(() => (0, 4096L), "ISystemProperties.FreeDiskSpaceWarning"));
    }

    [Fact]
    public void ReadOptionalInt64_PropagatesOtherHResultFailures()
    {
        var exception = Assert.Throws<VirtualBoxComException>(() =>
            MachineRuntimeOperations.ReadOptionalInt64(() => (EFail, 0L), "ISystemProperties.FreeDiskSpaceWarning"));
        Assert.Equal("ISystemProperties.FreeDiskSpaceWarning", exception.Operation);
        Assert.Equal(EFail, exception.ErrorCode);
    }

    [Fact]
    public void ReadOptionalUInt32_ReturnsNullForNotImplemented()
    {
        Assert.Null(MachineRuntimeOperations.ReadOptionalUInt32(() => (ENotImpl, 0u), "ISystemProperties.FreeDiskSpacePercentWarning"));
    }

    [Fact]
    public void ReadOptionalUInt32_PreservesImplementedValue()
    {
        Assert.Equal(25u, MachineRuntimeOperations.ReadOptionalUInt32(() => (0, 25u), "ISystemProperties.FreeDiskSpacePercentWarning"));
    }

    [Fact]
    public void ReadOptionalUInt32_PropagatesOtherHResultFailures()
    {
        var exception = Assert.Throws<VirtualBoxComException>(() =>
            MachineRuntimeOperations.ReadOptionalUInt32(() => (EFail, 0u), "ISystemProperties.FreeDiskSpacePercentWarning"));
        Assert.Equal("ISystemProperties.FreeDiskSpacePercentWarning", exception.Operation);
        Assert.Equal(EFail, exception.ErrorCode);
    }
}

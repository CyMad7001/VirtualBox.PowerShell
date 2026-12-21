using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxRuntimeTests
{
    [Fact]
    public void HResultAcceptsSuccessAndInformationalCodes()
    {
        HResult.ThrowIfFailed(0, "S_OK");
        HResult.ThrowIfFailed(1, "S_FALSE");
    }

    [Fact]
    public void HResultPreservesFailureCodeAndOperation()
    {
        const int failure = unchecked((int)0x80004005);
        var exception = Assert.Throws<VirtualBoxComException>(() => HResult.ThrowIfFailed(failure, "IVirtualBox.Test"));
        Assert.Equal(failure, exception.HResult);
        Assert.Equal("IVirtualBox.Test", exception.Operation);
    }

    [Fact]
    public void ComObjectLeaseInvalidatesValueAfterDisposal()
    {
        var lease = new ComObjectLease<object>(new object());
        Assert.NotNull(lease.Value);
        lease.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = lease.Value);
    }

    [Fact]
    public void BstrRoundTripsOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var value = BStrHandle.Allocate("VirtualBox Automation");
        Assert.Equal("VirtualBox Automation", value.ToManagedString());
    }

    [Fact]
    public void VariantRoundTripsOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var value = ComVariantHandle.FromObject("VirtualBox VARIANT");
        Assert.Equal("VirtualBox VARIANT", value.ToManagedObject());
    }

    [Fact]
    public void BstrSafeArrayRoundTripsOnWindows()
    {
        if (!OperatingSystem.IsWindows()) return;
        var expected = new[] { "headless", "gui", "separate" };
        using var value = ComSafeArrayMarshaller.CreateBstrArray(expected);
        Assert.Equal(expected, ComSafeArrayMarshaller.ReadBstrArray(value));
    }
}

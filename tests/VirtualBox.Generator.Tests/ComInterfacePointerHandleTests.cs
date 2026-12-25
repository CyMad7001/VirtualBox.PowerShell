using System;
using System.Collections.Generic;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComInterfacePointerHandleTests
{
    [Fact]
    public void ConstructorRejectsNullPointer()
    {
        Assert.Throws<ArgumentException>(() => new ComInterfacePointerHandle(IntPtr.Zero));
    }

    [Fact]
    public void DisposeReleasesTheOwnedReferenceExactlyOnce()
    {
        var released = new List<IntPtr>();
        var pointer = new IntPtr(42);
        var handle = new ComInterfacePointerHandle(pointer, released.Add);

        Assert.False(handle.IsInvalid);
        Assert.Equal(pointer, handle.DangerousGetHandle());

        handle.Dispose();
        handle.Dispose();

        Assert.True(handle.IsClosed);
        Assert.Equal(new[] { pointer }, released);
    }

    [Fact]
    public void ReleaseFailureDoesNotEscapeSafeHandleDisposal()
    {
        var handle = new ComInterfacePointerHandle(new IntPtr(7), _ =>
            throw new InvalidOperationException("Simulated release failure."));

        var exception = Record.Exception(handle.Dispose);

        Assert.Null(exception);
        Assert.True(handle.IsClosed);
    }

    [Fact]
    public void FromOwnedIUnknownRejectsNullBeforePlatformCheck()
    {
        Assert.Throws<ArgumentException>(() => ComObjectMarshaller.FromOwnedIUnknown<object>(IntPtr.Zero));
    }
}

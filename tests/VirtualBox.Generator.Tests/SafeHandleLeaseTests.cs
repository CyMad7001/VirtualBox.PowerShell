using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class SafeHandleLeaseTests
{
    [Fact]
    public void LeaseDefersReleaseUntilTheOperationCompletes()
    {
        var released = new List<IntPtr>();
        var pointer = new IntPtr(42);
        var handle = new ComInterfacePointerHandle(pointer, released.Add);
        var lease = new SafeHandleLease(handle);

        handle.Dispose();

        // SafeHandle remains open while the DangerousAddRef lease is outstanding.
        Assert.False(handle.IsClosed);
        Assert.Empty(released);
        Assert.Equal(pointer, lease.DangerousGetHandle());

        lease.Dispose();
        lease.Dispose();

        Assert.Equal(new[] { pointer }, released);
        Assert.True(handle.IsClosed);
        Assert.Throws<ObjectDisposedException>(() => lease.DangerousGetHandle());
    }

    [Fact]
    public void LeaseRejectsAnAlreadyDisposedHandle()
    {
        var handle = new ComInterfacePointerHandle(new IntPtr(7), _ => { });
        handle.Dispose();

        Assert.Throws<ObjectDisposedException>(() => new SafeHandleLease(handle));
    }
}

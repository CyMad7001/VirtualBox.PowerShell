using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMediumLockTests
{
    [Fact]
    public void DisposeAbandonsAndReleasesTokenExactlyOnce()
    {
        var events = new List<string>();
        var lease = new TrackingDisposable(() => events.Add("release"));
        var mediumLock = new VirtualBox.Runtime.VirtualBoxMediumLock(
            lease,
            () => events.Add("abandon"),
            () => events.Add("owner-release"),
            VirtualBox.Runtime.VirtualBoxMediumLockMode.Read);

        Assert.Equal(VirtualBox.Runtime.VirtualBoxMediumLockMode.Read, mediumLock.Mode);
        Assert.False(mediumLock.IsDisposed);

        mediumLock.Dispose();
        mediumLock.Dispose();

        Assert.Equal(new[] { "abandon", "release", "owner-release" }, events);
        Assert.True(mediumLock.IsDisposed);
    }

    [Fact]
    public void ConcurrentDisposeRunsTokenCleanupExactlyOnce()
    {
        var lease = new TrackingDisposable(() => { });
        var abandonCount = 0;
        var ownerReleaseCount = 0;
        var mediumLock = new VirtualBox.Runtime.VirtualBoxMediumLock(
            lease,
            () => System.Threading.Interlocked.Increment(ref abandonCount),
            () => System.Threading.Interlocked.Increment(ref ownerReleaseCount),
            VirtualBox.Runtime.VirtualBoxMediumLockMode.Read);

        Parallel.For(0, 16, _ => mediumLock.Dispose());

        Assert.Equal(1, abandonCount);
        Assert.Equal(1, lease.DisposeCount);
        Assert.Equal(1, ownerReleaseCount);
        Assert.True(mediumLock.IsDisposed);
    }

    [Fact]
    public void DisposeKeepsTokenAndOwnerGuardWhenAbandonFailsAndAllowsRetry()
    {
        var lease = new TrackingDisposable(() => { });
        var abandonAttempts = 0;
        var ownerReleaseCount = 0;
        var mediumLock = new VirtualBox.Runtime.VirtualBoxMediumLock(
            lease,
            () =>
            {
                if (System.Threading.Interlocked.Increment(ref abandonAttempts) == 1)
                    throw new InvalidOperationException("Abandon failed.");
            },
            () => ownerReleaseCount++,
            VirtualBox.Runtime.VirtualBoxMediumLockMode.Write);

        Assert.Throws<InvalidOperationException>(() => mediumLock.Dispose());

        Assert.Equal(1, abandonAttempts);
        Assert.Equal(0, lease.DisposeCount);
        Assert.Equal(0, ownerReleaseCount);
        Assert.False(mediumLock.IsDisposed);

        mediumLock.Dispose();

        Assert.Equal(2, abandonAttempts);
        Assert.Equal(1, lease.DisposeCount);
        Assert.Equal(1, ownerReleaseCount);
        Assert.True(mediumLock.IsDisposed);
    }

    private sealed class TrackingDisposable : IDisposable
    {
        private readonly Action _onDispose;
        public TrackingDisposable(Action onDispose) => _onDispose = onDispose;
        public int DisposeCount { get; private set; }
        public void Dispose()
        {
            DisposeCount++;
            _onDispose();
        }
    }
}

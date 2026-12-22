using System;
using System.Threading.Tasks;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxComSessionLifetimeTests
{
    [Fact]
    public void Dispose_IsIdempotent_AndRawThrowsAfterDisposal()
    {
        var instance = new object();
        var session = new VirtualBoxComSession(VirtualBoxReleaseProfile.Resolve("7.2.24"), instance);

        Assert.Same(instance, session.Raw);

        session.Dispose();
        session.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _ = session.Raw);
    }

    [Fact]
    public async Task ConcurrentDispose_IsSafe_AndRawThrowsAfterDisposal()
    {
        var session = new VirtualBoxComSession(VirtualBoxReleaseProfile.Resolve("7.2.24"), new object());

        await Task.WhenAll(
            Task.Run(session.Dispose),
            Task.Run(session.Dispose),
            Task.Run(session.Dispose),
            Task.Run(session.Dispose));

        Assert.Throws<ObjectDisposedException>(() => _ = session.Raw);
    }
}

using System;
using System.Collections.Generic;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxProgressLifecycleTests
{
    [Fact]
    public void Dispose_ReleasesProgressBeforeUnlockingSession()
    {
        var calls = new List<string>();

        VirtualBoxProgress.ReleaseProgressThenSession(
            () => calls.Add("progress"),
            () => calls.Add("session"));

        Assert.Equal(new[] { "progress", "session" }, calls);
    }

    [Fact]
    public void Dispose_UnlocksSessionEvenWhenProgressReleaseFails()
    {
        var sessionReleased = false;

        Assert.Throws<InvalidOperationException>(() =>
            VirtualBoxProgress.ReleaseProgressThenSession(
                () => throw new InvalidOperationException("progress release failed"),
                () => sessionReleased = true));

        Assert.True(sessionReleased);
    }
}

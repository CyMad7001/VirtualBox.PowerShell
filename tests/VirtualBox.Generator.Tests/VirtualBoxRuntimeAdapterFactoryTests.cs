using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxRuntimeAdapterFactoryTests
{
    [Fact]
    public void CreateRejectsSessionActivatedForDifferentReleaseFamily()
    {
        var requestedProfile = VirtualBoxReleaseProfile.Resolve("6.1.50");
        var activatedProfile = VirtualBoxReleaseProfile.Resolve("7.2.24");
        using var session = new VirtualBoxComSession(activatedProfile, new object());

        var exception = Assert.Throws<ArgumentException>(
            () => VirtualBoxRuntimeAdapterFactory.Create(requestedProfile, session));

        Assert.Contains(activatedProfile.InteropNamespace, exception.Message);
        Assert.Contains(requestedProfile.InteropNamespace, exception.Message);
        Assert.Equal("session", exception.ParamName);
    }
}

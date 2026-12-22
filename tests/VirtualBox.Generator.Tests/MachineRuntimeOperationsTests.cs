using VirtualBox.Interop.V7_2_24;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class MachineRuntimeOperationsTests
{
    [Fact]
    public void UnlockLaunchSession_ReleasesCallerSharedLockWhenSessionReportsUnlocked()
    {
        var unlockCalled = false;

        MachineRuntimeOperations.UnlockLaunchSession(
            () => SessionState.Unlocked,
            () =>
            {
                unlockCalled = true;
                return 0;
            });

        Assert.True(unlockCalled);
    }

    [Fact]
    public void UnlockLaunchSession_PropagatesUnlockFailure()
    {
        var exception = Assert.Throws<VirtualBoxComException>(() =>
            MachineRuntimeOperations.UnlockLaunchSession(
                () => SessionState.Unlocked,
                () => unchecked((int)0x80004005)));

        Assert.Contains("ISession.UnlockMachine", exception.Message);
    }
}

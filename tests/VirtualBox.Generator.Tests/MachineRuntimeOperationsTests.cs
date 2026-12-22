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
    public void UnlockSessionForState_ReleasesSharedLockWhenSessionReportsUnlocked()
    {
        var unlockCalled = false;

        MachineRuntimeOperations.UnlockSessionForState(
            SessionState.Unlocked,
            () =>
            {
                unlockCalled = true;
                return 0;
            });

        Assert.True(unlockCalled);
    }

    [Theory]
    [InlineData(SessionState.Null)]
    [InlineData(SessionState.Unlocking)]
    public void UnlockSessionForState_DoesNotUnlockSessionAlreadyNullOrUnlocking(SessionState state)
    {
        var unlockCalled = false;

        MachineRuntimeOperations.UnlockSessionForState(state, () =>
        {
            unlockCalled = true;
            return 0;
        });

        Assert.False(unlockCalled);
    }

    [Fact]
    public void UnlockLaunchSession_ReleasesCallerLockEvenWhenSessionIsAlreadyUnlocking()
    {
        var unlockCalled = false;

        MachineRuntimeOperations.UnlockLaunchSession(
            () => SessionState.Unlocking,
            () =>
            {
                unlockCalled = true;
                return 0;
            });

        Assert.True(unlockCalled);
    }

    [Fact]
    public void UnlockLaunchSession_PropagatesFailureWhenSessionRemainsLocked()
    {
        var exception = Assert.Throws<VirtualBoxComException>(() =>
            MachineRuntimeOperations.UnlockLaunchSession(
                () => SessionState.Locked,
                () => unchecked((int)0x80004005)));

        Assert.Contains("ISession.UnlockMachine", exception.Message);
    }
}

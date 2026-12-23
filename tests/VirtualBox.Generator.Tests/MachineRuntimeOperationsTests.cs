using System;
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

    [Theory]
    [InlineData((int)VirtualBoxConsoleCommand.Pause, 11, "Pause", "IConsole.Pause")]
    [InlineData((int)VirtualBoxConsoleCommand.Resume, 12, "Resume", "IConsole.Resume")]
    [InlineData((int)VirtualBoxConsoleCommand.Reset, 13, "Reset", "IConsole.Reset")]
    [InlineData((int)VirtualBoxConsoleCommand.PowerButton, 14, "PowerButton", "IConsole.PowerButton")]
    [InlineData((int)VirtualBoxConsoleCommand.SleepButton, 15, "SleepButton", "IConsole.SleepButton")]
    public void DispatchConsoleCommand_InvokesMatchingOperation(
        int commandValue,
        int expectedResult,
        string expectedCall,
        string expectedOperation)
    {
        var command = (VirtualBoxConsoleCommand)commandValue;
        string? invoked = null;
        var console = new object();
        var result = MachineRuntimeOperations.DispatchConsoleCommand(
            console,
            command,
            _ => { invoked = "Pause"; return 11; },
            _ => { invoked = "Resume"; return 12; },
            _ => { invoked = "Reset"; return 13; },
            _ => { invoked = "PowerButton"; return 14; },
            _ => { invoked = "SleepButton"; return 15; });

        Assert.Equal(expectedCall, invoked);
        Assert.Equal(expectedResult, result.Result);
        Assert.Equal(expectedOperation, result.Operation);
    }

    [Fact]
    public void DispatchConsoleCommand_RejectsUnknownCommand()
    {
        var console = new object();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MachineRuntimeOperations.DispatchConsoleCommand(
                console,
                (VirtualBoxConsoleCommand)999,
                _ => 0,
                _ => 0,
                _ => 0,
                _ => 0,
                _ => 0));
    }
}

using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class RealVirtualBoxIntegrationFactAttribute : FactAttribute
{
    public RealVirtualBoxIntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("VBOX_RUN_REAL_COM_INTEGRATION") != "1")
            Skip = "Runs only in the opt-in Windows workflow with VirtualBox installed.";
    }
}

public sealed class VirtualBoxRuntimeIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void ConnectsAndExercisesTheInstalledVirtualBoxRuntime()
    {
        var machineName = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_MACHINE_NAME");
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(machineName));
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);

        Assert.StartsWith(apiVersion!, connection.Version);
        Assert.NotNull(connection.RawObject);
        Assert.False(string.IsNullOrWhiteSpace(connection.HomeFolder));

        using var host = connection.GetHostObject();
        using var systemProperties = connection.GetSystemPropertiesObject();
        Assert.NotNull(host.Value);
        Assert.NotNull(systemProperties.Value);

        var machines = connection.GetMachines();
        try
        {
            Assert.Contains(machines, item => item.Name == machineName);
        }
        finally
        {
            foreach (var item in machines)
                item.Dispose();
        }

        using var machine = connection.FindMachine(machineName!);
        Assert.Equal(machineName, machine.Name);
        Assert.False(string.IsNullOrWhiteSpace(machine.Id));
        Assert.Equal("PoweredOff", machine.State.ToString());
        Assert.True(machine.CPUCount > 0);
        Assert.True(machine.MemorySize > 0);
        machine.SaveSettings();

        // The workflow provisions this VM specifically for integration testing and
        // unregisters it with --delete in its finally block. Snapshot operations are
        // therefore exercised without mutating a user's existing virtual machines.
        string snapshotId;
        using (var snapshot = machine.TakeSnapshot(
            "Runtime integration snapshot",
            "Created by the VirtualBox.PowerShell runtime integration test."))
        {
            snapshot.Progress.WaitForCompletion(120_000);
            snapshotId = snapshot.SnapshotId;
            Assert.False(string.IsNullOrWhiteSpace(snapshotId));
        }

        using (var deleteProgress = machine.DeleteSnapshot(snapshotId))
            deleteProgress.WaitForCompletion(120_000);

        // Verify live snapshots and power control through a shared session while
        // the disposable VM is running, then power it down before harness cleanup.
        using (var launch = machine.Launch("headless"))
            launch.WaitForCompletion(120_000);
        Assert.Equal("Running", machine.State.ToString());

        // Dispose the progress/session owner before attempting to relaunch. Some
        // VirtualBox releases keep the machine locked until this object is disposed.
        using (var saveState = machine.SaveState())
        {
            saveState.WaitForCompletion(120_000);
            Assert.Equal("Saved", machine.State.ToString());
        }

        // VirtualBox 7.0 can retain the VM-process lock briefly after SaveState.
        // Retry only its specific busy HRESULT; the progress owner is already disposed.
        var resumeTimeout = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                using var resume = machine.Launch("headless");
                resume.WaitForCompletion(120_000);
                break;
            }
            catch (Exception exception) when (
                exception.HResult == unchecked((int)0x80BB0007) &&
                resumeTimeout.Elapsed < TimeSpan.FromSeconds(10))
            {
                System.Threading.Thread.Sleep(100);
            }
        }
        Assert.Equal("Running", machine.State.ToString());

        string liveSnapshotId;
        using (var liveSnapshot = machine.TakeSnapshot(
            "Runtime live integration snapshot",
            "Created while the disposable integration VM is running.",
            pause: false))
        {
            liveSnapshot.Progress.WaitForCompletion(120_000);
            liveSnapshotId = liveSnapshot.SnapshotId;
        }

        using (var deleteLiveProgress = machine.DeleteSnapshot(liveSnapshotId))
            deleteLiveProgress.WaitForCompletion(120_000);

        using (var powerDown = machine.PowerDown())
            powerDown.WaitForCompletion(120_000);
        Assert.Equal("PoweredOff", machine.State.ToString());
    }
}

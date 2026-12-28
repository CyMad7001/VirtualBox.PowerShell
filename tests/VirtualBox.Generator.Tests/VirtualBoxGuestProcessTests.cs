using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestProcessTests
{
    [Fact]
    public void AllSupportedReleasesExposeGuestProcessContracts()
    {
        AssertProcessCreate(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), hasWorkingDirectory: false);
        AssertProcessCreate(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), hasWorkingDirectory: false);
        AssertProcessCreate(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), hasWorkingDirectory: true);
        AssertProcessCreate(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), hasWorkingDirectory: true);

        AssertProcess(typeof(VirtualBox.Interop.V6_1_4.IProcess));
        AssertProcess(typeof(VirtualBox.Interop.V7_0_6.IProcess));
        AssertProcess(typeof(VirtualBox.Interop.V7_1_8.IProcess));
        AssertProcess(typeof(VirtualBox.Interop.V7_2_24.IProcess));
    }

    [Fact]
    public void ProcessWrapperExposesStatusWaitAndTerminationAndReleasesOnce()
    {
        var lease = new DisposableProbe();
        var terminateCalls = 0;
        var process = new VirtualBoxGuestProcess(lease, () => 1234, () => 100, () => 7,
            (flags, timeout) => { Assert.Equal(2u, flags); Assert.Equal(500u, timeout); return 2; },
            () => terminateCalls++);

        Assert.Equal(1234u, process.ProcessId);
        Assert.Equal(100, process.Status);
        Assert.Equal(7, process.ExitCode);
        Assert.True(process.WaitForExit(500));
        process.Terminate();
        process.Dispose();
        process.Dispose();

        Assert.Equal(1, terminateCalls);
        Assert.Equal(1, lease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => _ = process.ProcessId);
        Assert.Throws<ObjectDisposedException>(() => process.WaitForExit());
        Assert.Throws<ObjectDisposedException>(() => process.Terminate());
    }

    [Fact]
    public void WaitForExitReturnsFalseWhenTimeoutExpires()
    {
        var process = new VirtualBoxGuestProcess(new DisposableProbe(), () => 9, () => 100, () => 0,
            (flags, timeout) => 5, () => { });
        Assert.False(process.WaitForExit(10));
        process.Dispose();
    }

    [Fact]
    public void GuestSessionStartsProcessesThroughTheConfiguredFactory()
    {
        var expected = new VirtualBoxGuestProcess(new DisposableProbe(), () => 42, () => 100, () => 0,
            (_, _) => 2, () => { });
        string? capturedExecutable = null;
        string[]? capturedArguments = null;
        string? capturedWorkingDirectory = null;
        uint capturedTimeout = 0;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            startProcess: (executable, arguments, workingDirectory, timeout) =>
            {
                capturedExecutable = executable;
                capturedArguments = arguments;
                capturedWorkingDirectory = workingDirectory;
                capturedTimeout = timeout;
                return expected;
            });

        Assert.Same(expected, session.StartProcess("/usr/bin/id", new[] { "-u", "-n" }, "/tmp", 1200));
        Assert.Equal("/usr/bin/id", capturedExecutable);
        Assert.Equal(new[] { "-u", "-n" }, capturedArguments!);
        Assert.Equal("/tmp", capturedWorkingDirectory);
        Assert.Equal(1200u, capturedTimeout);
        session.Dispose();
        expected.Dispose();
    }

    [Fact]
    public void GuestSessionValidatesProcessInputsAndReportsUnsupportedCreation()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.StartProcess(" "));
        Assert.Throws<ArgumentException>(() => session.StartProcess("/bin/true", workingDirectory: " "));
        Assert.Throws<ArgumentException>(() => session.StartProcess("/bin/true", new string[] { null! }));
        Assert.Throws<NotSupportedException>(() => session.StartProcess("/bin/true"));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.StartProcess("/bin/true"));
    }

    private static void AssertProcessCreate(Type session, bool hasWorkingDirectory)
    {
        var parameters = hasWorkingDirectory
            ? new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr).MakeByRefType() }
            : new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr).MakeByRefType() };
        var method = session.GetMethod("ProcessCreate", parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertProcess(Type process)
    {
        AssertMethod(process, "PID", typeof(uint).MakeByRefType());
        var status = process.GetMethod("Status");
        Assert.NotNull(status);
        Assert.Equal("ProcessStatus", status!.GetParameters()[0].ParameterType.GetElementType()!.Name);
        AssertMethod(process, "ExitCode", typeof(int).MakeByRefType());
        var wait = process.GetMethod("WaitFor");
        Assert.NotNull(wait);
        Assert.Equal(typeof(uint), wait!.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(uint), wait.GetParameters()[1].ParameterType);
        Assert.Equal("ProcessWaitResult", wait.GetParameters()[2].ParameterType.GetElementType()!.Name);
        Assert.Equal(typeof(int), wait.ReturnType);
        AssertMethod(process, "Terminate");
    }

    private static void AssertMethod(Type declaringType, string name, params Type[] parameters)
    {
        var method = declaringType.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private sealed class DisposableProbe : IDisposable
    {
        public int DisposeCount { get; private set; }
        public void Dispose() => DisposeCount++;
    }
    [Fact]
    public void DisposingGuestSessionAlsoDisposesProcessesItCreated()
    {
        var processLease = new DisposableProbe();
        var process = new VirtualBoxGuestProcess(processLease, () => 77, () => 100, () => 0,
            (_, _) => 2, () => { });
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            startProcess: (_, _, _, _) => process);

        var returned = session.StartProcess("/bin/true");
        Assert.Same(process, returned);
        session.Dispose();

        Assert.Equal(1, processLease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => process.ProcessId);
    }

}

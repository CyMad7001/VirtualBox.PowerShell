using System;
using System.Collections.Generic;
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
        Assert.Equal(VirtualBoxGuestProcessStatus.Started, process.StatusKind);
        Assert.Equal(7, process.ExitCode);
        Assert.True(process.WaitForExit(500));
        process.Terminate();
        process.Dispose();
        process.Dispose();

        Assert.Equal(1, terminateCalls);
        Assert.Equal(1, lease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => _ = process.ProcessId);
        Assert.Throws<ObjectDisposedException>(() => _ = process.StatusKind);
        Assert.Throws<ObjectDisposedException>(() => process.WaitForExit());
        Assert.Throws<ObjectDisposedException>(() => process.Terminate());
    }

    [Fact]
    public void TypedProcessStatusPreservesUnknownFutureValues()
    {
        var process = new VirtualBoxGuestProcess(new DisposableProbe(), () => 1, () => 777, () => 0,
            (_, _) => 0, () => { });
        Assert.Equal(777, process.Status);
        Assert.Equal((VirtualBoxGuestProcessStatus)777, process.StatusKind);
        process.Dispose();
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
            ? new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint), typeof(IntPtr).MakeByRefType() }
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


    [Fact]
    public void AllSupportedReleasesExposeGuestProcessStreamContractsAndCaptureFlags()
    {
        AssertProcessStreamContract(typeof(VirtualBox.Interop.V6_1_4.IProcess), typeof(VirtualBox.Interop.V6_1_4.ProcessCreateFlag), typeof(VirtualBox.Interop.V6_1_4.ProcessInputFlag), typeof(VirtualBox.Interop.V6_1_4.ProcessWaitForFlag), typeof(VirtualBox.Interop.V6_1_4.ProcessWaitResult));
        AssertProcessStreamContract(typeof(VirtualBox.Interop.V7_0_6.IProcess), typeof(VirtualBox.Interop.V7_0_6.ProcessCreateFlag), typeof(VirtualBox.Interop.V7_0_6.ProcessInputFlag), typeof(VirtualBox.Interop.V7_0_6.ProcessWaitForFlag), typeof(VirtualBox.Interop.V7_0_6.ProcessWaitResult));
        AssertProcessStreamContract(typeof(VirtualBox.Interop.V7_1_8.IProcess), typeof(VirtualBox.Interop.V7_1_8.ProcessCreateFlag), typeof(VirtualBox.Interop.V7_1_8.ProcessInputFlag), typeof(VirtualBox.Interop.V7_1_8.ProcessWaitForFlag), typeof(VirtualBox.Interop.V7_1_8.ProcessWaitResult));
        AssertProcessStreamContract(typeof(VirtualBox.Interop.V7_2_24.IProcess), typeof(VirtualBox.Interop.V7_2_24.ProcessCreateFlag), typeof(VirtualBox.Interop.V7_2_24.ProcessInputFlag), typeof(VirtualBox.Interop.V7_2_24.ProcessWaitForFlag), typeof(VirtualBox.Interop.V7_2_24.ProcessWaitResult));
        Assert.Equal(16, (int)VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput);
        Assert.Equal(32, (int)VirtualBoxGuestProcessOutputOptions.CaptureStandardError);
        Assert.Equal(1, (int)VirtualBoxGuestProcessCreationOptions.WaitForProcessStartOnly);
        Assert.Equal(2, (int)VirtualBoxGuestProcessCreationOptions.IgnoreOrphanedProcesses);
        Assert.Equal(4, (int)VirtualBoxGuestProcessCreationOptions.Hidden);
        Assert.Equal(8, (int)VirtualBoxGuestProcessCreationOptions.Profile);
        Assert.Equal(16, (int)VirtualBoxGuestProcessCreationOptions.WaitForStandardOutput);
        Assert.Equal(32, (int)VirtualBoxGuestProcessCreationOptions.WaitForStandardError);
        Assert.Equal(64, (int)VirtualBoxGuestProcessCreationOptions.ExpandArguments);
        Assert.Equal(128, (int)VirtualBoxGuestProcessCreationOptions.UnquotedArguments);
        Assert.Equal(0, (int)VirtualBoxGuestProcessStreamHandle.StandardInput);
        Assert.Equal(1, (int)VirtualBoxGuestProcessStreamHandle.StandardOutput);
        Assert.Equal(2, (int)VirtualBoxGuestProcessStreamHandle.StandardError);
        Assert.Equal(1, (int)VirtualBoxGuestProcessInputOptions.EndOfFile);
    }

    private static void AssertProcessStreamContract(Type process, Type createFlags, Type inputFlags, Type waitForFlags, Type waitResult)
    {
        var read = process.GetMethod("Read", new[] { typeof(uint), typeof(uint), typeof(uint), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(read);
        Assert.Equal(typeof(int), read!.ReturnType);
        var write = process.GetMethod("Write", new[] { typeof(uint), typeof(uint), typeof(IntPtr), typeof(uint), typeof(uint).MakeByRefType() });
        Assert.NotNull(write);
        Assert.Equal(typeof(int), write!.ReturnType);
        foreach (var property in new[] { "ExecutablePath", "Name", "Arguments", "Environment" })
        {
            var getter = process.GetMethod(property, new[] { typeof(IntPtr).MakeByRefType() });
            Assert.NotNull(getter);
            Assert.Equal(typeof(int), getter!.ReturnType);
        }
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(createFlags, "WaitForProcessStartOnly")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(createFlags, "IgnoreOrphanedProcesses")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(createFlags, "Hidden")));
        Assert.Equal(8, Convert.ToInt32(Enum.Parse(createFlags, "Profile")));
        Assert.Equal(16, Convert.ToInt32(Enum.Parse(createFlags, "WaitForStdOut")));
        Assert.Equal(32, Convert.ToInt32(Enum.Parse(createFlags, "WaitForStdErr")));
        Assert.Equal(64, Convert.ToInt32(Enum.Parse(createFlags, "ExpandArguments")));
        Assert.Equal(128, Convert.ToInt32(Enum.Parse(createFlags, "UnquotedArguments")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(inputFlags, "EndOfFile")));
        var waitForArray = process.GetMethod("WaitForArray", new[] { typeof(IntPtr), typeof(uint), waitResult.MakeByRefType() });
        Assert.NotNull(waitForArray);
        Assert.Equal(typeof(int), waitForArray!.ReturnType);
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(waitForFlags, "Start")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(waitForFlags, "Terminate")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(waitForFlags, "StdIn")));
        Assert.Equal(8, Convert.ToInt32(Enum.Parse(waitForFlags, "StdOut")));
        Assert.Equal(16, Convert.ToInt32(Enum.Parse(waitForFlags, "StdErr")));
        Assert.Equal(0, Convert.ToInt32(Enum.Parse(waitResult, "None")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(waitResult, "Start")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(waitResult, "Terminate")));
        Assert.Equal(3, Convert.ToInt32(Enum.Parse(waitResult, "Status")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(waitResult, "Error")));
        Assert.Equal(5, Convert.ToInt32(Enum.Parse(waitResult, "Timeout")));
        Assert.Equal(6, Convert.ToInt32(Enum.Parse(waitResult, "StdIn")));
        Assert.Equal(7, Convert.ToInt32(Enum.Parse(waitResult, "StdOut")));
        Assert.Equal(8, Convert.ToInt32(Enum.Parse(waitResult, "StdErr")));
        Assert.Equal(9, Convert.ToInt32(Enum.Parse(waitResult, "WaitFlagNotSupported")));
    }

    [Fact]
    public void ProcessStatusValuesMatchAllSupportedSdkReleases()
    {
        AssertProcessStatus(typeof(VirtualBox.Interop.V6_1_4.ProcessStatus));
        AssertProcessStatus(typeof(VirtualBox.Interop.V7_0_6.ProcessStatus));
        AssertProcessStatus(typeof(VirtualBox.Interop.V7_1_8.ProcessStatus));
        AssertProcessStatus(typeof(VirtualBox.Interop.V7_2_24.ProcessStatus));

        Assert.Equal(0, (int)VirtualBoxGuestProcessStatus.Undefined);
        Assert.Equal(10, (int)VirtualBoxGuestProcessStatus.Starting);
        Assert.Equal(100, (int)VirtualBoxGuestProcessStatus.Started);
        Assert.Equal(110, (int)VirtualBoxGuestProcessStatus.Paused);
        Assert.Equal(480, (int)VirtualBoxGuestProcessStatus.Terminating);
        Assert.Equal(500, (int)VirtualBoxGuestProcessStatus.TerminatedNormally);
        Assert.Equal(510, (int)VirtualBoxGuestProcessStatus.TerminatedSignal);
        Assert.Equal(511, (int)VirtualBoxGuestProcessStatus.TerminatedAbnormally);
        Assert.Equal(512, (int)VirtualBoxGuestProcessStatus.TimedOutKilled);
        Assert.Equal(513, (int)VirtualBoxGuestProcessStatus.TimedOutAbnormally);
        Assert.Equal(600, (int)VirtualBoxGuestProcessStatus.Down);
        Assert.Equal(800, (int)VirtualBoxGuestProcessStatus.Error);
    }

    private static void AssertProcessStatus(Type sdkStatus)
    {
        var expected = new[]
        {
            ("Undefined", 0), ("Starting", 10), ("Started", 100), ("Paused", 110),
            ("Terminating", 480), ("TerminatedNormally", 500), ("TerminatedSignal", 510),
            ("TerminatedAbnormally", 511), ("TimedOutKilled", 512), ("TimedOutAbnormally", 513),
            ("Down", 600), ("Error", 800)
        };
        foreach (var item in expected)
            Assert.Equal(item.Item2, Convert.ToInt32(Enum.Parse(sdkStatus, item.Item1)));
    }

    [Fact]
    public void ProcessCreationOptionsAreMarshalledAsDistinctSdkFlagsWithoutDuplicates()
    {
        var creation = VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions.WaitForProcessStartOnly |
            VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions.Hidden |
            VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions.ExpandArguments;
        Assert.Equal(new[] { 1, 4, 64 }, VirtualBoxMachineSession.BuildGuestProcessCreateFlags(
            VirtualBoxGuestProcessOutputOptions.None, creation));

        Assert.Equal(new[] { 16, 32 }, VirtualBoxMachineSession.BuildGuestProcessCreateFlags(
            VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError,
            VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions.None));

        Assert.Equal(new[] { 16, 32 }, VirtualBoxMachineSession.BuildGuestProcessCreateFlags(
            VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError,
            VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions.WaitForStandardOutput |
                VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions.WaitForStandardError));

        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualBoxMachineSession.BuildGuestProcessCreateFlags(
            VirtualBoxGuestProcessOutputOptions.None, (VirtualBox.Runtime.VirtualBoxGuestProcessCreationOptions)256));
    }

    [Fact]
    public void ProcessWrapperReadsSelectedOutputAndWritesInputWithEof()
    {
        var lease = new DisposableProbe();
        var lastStream = VirtualBoxGuestProcessStreamHandle.StandardOutput;
        var writtenInput = new List<byte>();
        var lastEof = false;
        var inputWriteCalls = 0;
        var process = new VirtualBoxGuestProcess(lease, () => 8, () => 100, () => 0,
            (_, _) => 2, () => { },
            (stream, count, timeout) => { lastStream = stream; Assert.Equal(64u, count); Assert.Equal(250u, timeout); return new byte[] { 1, 2, 3 }; },
            (data, eof, timeout) =>
            {
                Assert.Equal(500u, timeout);
                inputWriteCalls++;
                if (eof) { lastEof = true; Assert.Empty(data); return 0; }
                var accepted = Math.Min(1, data.Length);
                for (var index = 0; index < accepted; index++) writtenInput.Add(data[index]);
                return (uint)accepted;
            },
            getExecutablePath: () => "/usr/bin/test-tool",
            getName: () => "test-tool",
            getArguments: () => new[] { "--version", "--quiet" },
            getEnvironment: () => new[] { "LANG=C", "PATH=/usr/bin" },
            waitForAny: (flags, timeout) =>
            {
                Assert.Equal(new[] { VirtualBoxGuestProcessWaitForFlag.Start, VirtualBoxGuestProcessWaitForFlag.StandardError }, flags);
                Assert.Equal(125u, timeout);
                return VirtualBoxGuestProcessWaitResult.StandardError;
            });

        Assert.Equal(new byte[] { 1, 2, 3 }, process.ReadOutput(VirtualBoxGuestProcessStreamHandle.StandardError, 64, 250));
        Assert.Equal(VirtualBoxGuestProcessStreamHandle.StandardError, lastStream);
        Assert.Equal("/usr/bin/test-tool", process.ExecutablePath);
        Assert.Equal("test-tool", process.Name);
        Assert.Equal(new[] { "--version", "--quiet" }, process.Arguments);
        Assert.Equal(new[] { "LANG=C", "PATH=/usr/bin" }, process.Environment);
        Assert.Equal(VirtualBoxGuestProcessWaitResult.StandardError, process.WaitForAny(new[] { VirtualBoxGuestProcessWaitForFlag.Start, VirtualBoxGuestProcessWaitForFlag.StandardError, VirtualBoxGuestProcessWaitForFlag.Start }, 125));
        Assert.Throws<ArgumentException>(() => process.WaitForAny(Array.Empty<VirtualBoxGuestProcessWaitForFlag>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => process.WaitForAny(new[] { VirtualBoxGuestProcessWaitForFlag.None }));
        Assert.Throws<ArgumentOutOfRangeException>(() => process.WaitForAny(new[] { (VirtualBoxGuestProcessWaitForFlag)99 }));
        Assert.Equal(3u, process.WriteInput(new byte[] { 4, 5, 6 }, endOfFile: true, timeoutMilliseconds: 500, bufferSize: 2));
        Assert.Equal(new byte[] { 4, 5, 6 }, writtenInput);
        Assert.Equal(4, inputWriteCalls);
        Assert.True(lastEof);
        Assert.Throws<ArgumentOutOfRangeException>(() => process.ReadOutput(VirtualBoxGuestProcessStreamHandle.StandardInput, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => process.WriteInput(Array.Empty<byte>(), bufferSize: 0));
        process.Dispose();
        Assert.Throws<ObjectDisposedException>(() => process.ReadOutput(VirtualBoxGuestProcessStreamHandle.StandardOutput, 1));
    }

}

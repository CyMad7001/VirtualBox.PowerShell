using System;
using System.Collections.Generic;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestProcessEventTests
{
    [Fact]
    public void ProcessEventSourceAndEventPayloadContractsMatchEverySupportedRelease()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IProcess), typeof(VirtualBox.Interop.V6_1_4.VBoxEventType), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessIOEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V6_1_4.ProcessStatus), typeof(VirtualBox.Interop.V6_1_4.ProcessInputStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IProcess), typeof(VirtualBox.Interop.V7_0_6.VBoxEventType), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessIOEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V7_0_6.ProcessStatus), typeof(VirtualBox.Interop.V7_0_6.ProcessInputStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IProcess), typeof(VirtualBox.Interop.V7_1_8.VBoxEventType), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessIOEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V7_1_8.ProcessStatus), typeof(VirtualBox.Interop.V7_1_8.ProcessInputStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IProcess), typeof(VirtualBox.Interop.V7_2_24.VBoxEventType), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessIOEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V7_2_24.ProcessStatus), typeof(VirtualBox.Interop.V7_2_24.ProcessInputStatus));
    }

    private static void AssertRelease(Type process, Type eventEnum, Type processEvent, Type processIoEvent, Type registeredEvent, Type stateEvent, Type inputEvent, Type outputEvent, Type processStatus, Type inputStatus)
    {
        AssertMethod(process, "EventSource", typeof(IntPtr).MakeByRefType());
        Assert.Equal(82, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessRegistered")));
        Assert.Equal(83, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessStateChanged")));
        Assert.Equal(84, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessInputNotify")));
        Assert.Equal(85, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessOutput")));
        Assert.Equal(new Guid("2405f0e5-6588-40a3-9b0a-68c05ba52c4b"), processEvent.GUID);
        Assert.Equal(new Guid("9ea9227c-e9bb-49b3-bfc7-c5171e93ef38"), processIoEvent.GUID);
        Assert.Equal(new Guid("1d89e2b3-c6ea-45b6-9d43-dc6f70cc9f02"), registeredEvent.GUID);
        Assert.Equal(new Guid("c365fb7b-4430-499f-92c8-8bed814a567a"), stateEvent.GUID);
        Assert.Equal(new Guid("0de887f2-b7db-4616-aac6-cfb94d89ba78"), inputEvent.GUID);
        Assert.Equal(new Guid("d3d5f1ee-bcb2-4905-a7ab-cc85448a742b"), outputEvent.GUID);
        AssertMethod(processEvent, "Process", typeof(IntPtr).MakeByRefType());
        AssertMethod(processEvent, "PID", typeof(uint).MakeByRefType());
        AssertMethod(processIoEvent, "Handle", typeof(uint).MakeByRefType());
        AssertMethod(processIoEvent, "Processed", typeof(uint).MakeByRefType());
        AssertMethod(registeredEvent, "Registered", typeof(int).MakeByRefType());
        AssertMethod(stateEvent, "Status", processStatus.MakeByRefType());
        AssertMethod(stateEvent, "Error", typeof(IntPtr).MakeByRefType());
        AssertMethod(inputEvent, "Status", inputStatus.MakeByRefType());
        AssertMethod(outputEvent, "Data", typeof(IntPtr).MakeByRefType());
    }

    private static void AssertMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void ProcessEventPayloadIsImmutableAndPreservesEventSpecificFields()
    {
        var bytes = new byte[] { 1, 2, 3 };
        var value = new VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType.OnGuestProcessOutput,
            processId: 42, handle: 1, processed: 3, data: bytes);
        bytes[0] = 99;
        Assert.Equal((uint?)42, value.ProcessId);
        Assert.Equal((uint?)1, value.Handle);
        Assert.Equal((uint?)3, value.Processed);
        Assert.Equal(new byte[] { 1, 2, 3 }, value.Data);
        var returned = value.Data!;
        returned[1] = 99;
        Assert.Equal(new byte[] { 1, 2, 3 }, value.Data);

        var registration = new VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType.OnGuestProcessRegistered,
            processId: 12, registered: true);
        Assert.Equal((bool?)true, registration.Registered);
        Assert.Null(registration.Status);

        var input = new VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType.OnGuestProcessInputNotify,
            processId: 13, inputStatus: 2, handle: 0, processed: 4);
        Assert.Equal((int?)2, input.InputStatus);
        Assert.Equal((uint?)0, input.Handle);
        Assert.Equal((uint?)4, input.Processed);

        var errorInfo = new VirtualBoxErrorInfo(unchecked((int)0x80004005), 17,
            "{c365fb7b-4430-499f-92c8-8bed814a567a}", "VBoxGuest", "guest process failed", null);
        var state = new VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType.OnGuestProcessStateChanged,
            processId: 7, status: 511, error: errorInfo);
        Assert.Equal((int?)511, state.Status);
        Assert.Same(errorInfo, state.Error);
        Assert.Equal("guest process failed", state.ErrorMessage);
        Assert.Null(state.InputStatus);
        Assert.Null(state.Data);
    }

    [Fact]
    public void ProcessSubscriptionDefaultsToAllEventsAndDisposesBeforeProcessLease()
    {
        var calls = new List<string>();
        IReadOnlyCollection<VirtualBoxGuestProcessEventType>? selected = null;
        var subscription = new VirtualBoxGuestProcessEventSubscription(
            new Probe(() => calls.Add("source")), new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")), _ => new VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType.OnGuestProcessOutput),
            () => calls.Add("unregister"));
        var process = new VirtualBoxGuestProcess(new Probe(() => calls.Add("process-lease")),
            () => 42, () => 0, () => 0, (_, _) => 0, () => { },
            subscribeEvents: types => { selected = types.ToArray(); return subscription; });
        Assert.Same(subscription, process.SubscribeEvents());
        Assert.Equal(new[] { VirtualBoxGuestProcessEventType.OnGuestProcessRegistered, VirtualBoxGuestProcessEventType.OnGuestProcessStateChanged,
            VirtualBoxGuestProcessEventType.OnGuestProcessInputNotify, VirtualBoxGuestProcessEventType.OnGuestProcessOutput }, selected);
        Assert.Equal(VirtualBoxGuestProcessEventType.OnGuestProcessOutput, subscription.WaitForEvent(150)!.Type);
        process.Dispose(); process.Dispose();
        Assert.Equal(new[] { "unregister", "pointer", "listener", "source", "process-lease" }, calls);
        Assert.Throws<ObjectDisposedException>(() => process.SubscribeEvents());
        Assert.Throws<ObjectDisposedException>(() => subscription.WaitForEvent());
    }

    [Fact]
    public void ProcessSubscriptionValidatesEventFiltersAndWaitTimeout()
    {
        var unsupported = new VirtualBoxGuestProcess(new Probe(), () => 1, () => 0, () => 0, (_, _) => 0, () => { });
        Assert.Throws<NotSupportedException>(() => unsupported.SubscribeEvents()); unsupported.Dispose();
        var process = new VirtualBoxGuestProcess(new Probe(), () => 1, () => 0, () => 0, (_, _) => 0, () => { },
            subscribeEvents: _ => new VirtualBoxGuestProcessEventSubscription(new Probe(), new Probe(), new Probe(), _ => null, () => { }));
        Assert.Throws<ArgumentException>(() => process.SubscribeEvents(Array.Empty<VirtualBoxGuestProcessEventType>()));
        Assert.Throws<ArgumentException>(() => process.SubscribeEvents(new[] { VirtualBoxGuestProcessEventType.OnGuestProcessOutput, VirtualBoxGuestProcessEventType.OnGuestProcessOutput }));
        Assert.Throws<ArgumentOutOfRangeException>(() => process.SubscribeEvents(new[] { (VirtualBoxGuestProcessEventType)999 }));
        var subscription = process.SubscribeEvents(new[] { VirtualBoxGuestProcessEventType.OnGuestProcessOutput });
        Assert.Throws<ArgumentOutOfRangeException>(() => subscription.WaitForEvent((uint)int.MaxValue + 1));
        process.Dispose();
    }

    private sealed class Probe : IDisposable
    {
        private readonly Action? _dispose;
        public Probe(Action? dispose = null) => _dispose = dispose;
        public void Dispose() => _dispose?.Invoke();
    }
}

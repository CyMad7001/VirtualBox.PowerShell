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
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IProcess), typeof(VirtualBox.Interop.V6_1_4.VBoxEventType), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V6_1_4.ProcessStatus), typeof(VirtualBox.Interop.V6_1_4.ProcessInputStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IProcess), typeof(VirtualBox.Interop.V7_0_6.VBoxEventType), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V7_0_6.ProcessStatus), typeof(VirtualBox.Interop.V7_0_6.ProcessInputStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IProcess), typeof(VirtualBox.Interop.V7_1_8.VBoxEventType), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V7_1_8.ProcessStatus), typeof(VirtualBox.Interop.V7_1_8.ProcessInputStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IProcess), typeof(VirtualBox.Interop.V7_2_24.VBoxEventType), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessRegisteredEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessStateChangedEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessInputNotifyEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestProcessOutputEvent), typeof(VirtualBox.Interop.V7_2_24.ProcessStatus), typeof(VirtualBox.Interop.V7_2_24.ProcessInputStatus));
    }

    private static void AssertRelease(Type process, Type eventEnum, Type processEvent, Type registeredEvent, Type stateEvent, Type inputEvent, Type outputEvent, Type processStatus, Type inputStatus)
    {
        AssertMethod(process, "EventSource", typeof(IntPtr).MakeByRefType());
        Assert.Equal(82, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessRegistered")));
        Assert.Equal(83, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessStateChanged")));
        Assert.Equal(84, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessInputNotify")));
        Assert.Equal(85, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessOutput")));
        AssertMethod(processEvent, "Process", typeof(IntPtr).MakeByRefType());
        AssertMethod(processEvent, "PID", typeof(uint).MakeByRefType());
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

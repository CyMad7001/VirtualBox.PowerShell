using System;
using System.Collections.Generic;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestFileEventTests
{
    [Fact]
    public void EventSubscriptionWaitsForAndReturnsImmutableEventSnapshots()
    {
        var calls = new List<string>();
        var subscription = new VirtualBoxGuestFileEventSubscription(
            new Probe(() => calls.Add("source")),
            new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")),
            timeout => { calls.Add($"wait:{timeout}"); return new VirtualBoxGuestFileEvent(VirtualBoxGuestFileEventType.OnGuestFileRead); },
            () => calls.Add("unregister"));

        var value = subscription.WaitForEvent(125);
        Assert.NotNull(value);
        Assert.Equal(VirtualBoxGuestFileEventType.OnGuestFileRead, value!.Type);
        Assert.Single(typeof(VirtualBoxGuestFileEvent).GetProperties().Where(property => !property.CanWrite));
        Assert.Contains("wait:125", calls);
        subscription.Dispose();
        subscription.Dispose();
        Assert.Equal(new[] { "wait:125", "unregister", "pointer", "listener", "source" }, calls);
        Assert.Throws<ObjectDisposedException>(() => subscription.WaitForEvent());
    }

    [Fact]
    public void EventSubscriptionReturnsNullWhenNoEventArrivesBeforeTimeout()
    {
        var subscription = new VirtualBoxGuestFileEventSubscription(new Probe(), new Probe(), new Probe(), _ => null, () => { });
        Assert.Null(subscription.WaitForEvent(0));
        subscription.Dispose();
    }

    [Fact]
    public void EventSubscriptionRejectsTimeoutsOutsideTheComRange()
    {
        var subscription = new VirtualBoxGuestFileEventSubscription(new Probe(), new Probe(), new Probe(), _ => null, () => { });
        Assert.Throws<ArgumentOutOfRangeException>(() => subscription.WaitForEvent((uint)int.MaxValue + 1));
        subscription.Dispose();
    }

    [Fact]
    public void GuestFileDisposesEventSubscriptionsBeforeClosingItsComHandle()
    {
        var calls = new List<string>();
        var subscription = new VirtualBoxGuestFileEventSubscription(
            new Probe(() => calls.Add("source")), new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")), _ => null, () => calls.Add("unregister"));
        var file = new VirtualBoxGuestFile(new Probe(() => calls.Add("file-lease")),
            () => calls.Add("file-close"), (_, _) => Array.Empty<byte>(), (_, _) => 0,
            (_, _) => 0, () => 0, _ => { }, subscribeEvents: _ => subscription);

        Assert.Same(subscription, file.SubscribeEvents());
        file.Dispose();
        file.Dispose();
        Assert.Equal(new[] { "unregister", "pointer", "listener", "source", "file-close", "file-lease" }, calls);
    }

    [Fact]
    public void GuestFileEventSubscriptionsValidateRequestedTypesAndAvailability()
    {
        var unsupported = CreateFile();
        Assert.Throws<NotSupportedException>(() => unsupported.SubscribeEvents());
        unsupported.Dispose();

        IReadOnlyCollection<VirtualBoxGuestFileEventType>? received = null;
        var subscription = new VirtualBoxGuestFileEventSubscription(new Probe(), new Probe(), new Probe(), _ => null, () => { });
        var file = new VirtualBoxGuestFile(new Probe(), () => { }, (_, _) => Array.Empty<byte>(), (_, _) => 0,
            (_, _) => 0, () => 0, _ => { }, subscribeEvents: types => { received = types.ToArray(); return subscription; });
        Assert.Same(subscription, file.SubscribeEvents());
        Assert.Equal(new[] {
            VirtualBoxGuestFileEventType.OnGuestFileStateChanged, VirtualBoxGuestFileEventType.OnGuestFileOffsetChanged,
            VirtualBoxGuestFileEventType.OnGuestFileRead, VirtualBoxGuestFileEventType.OnGuestFileWrite,
            VirtualBoxGuestFileEventType.OnGuestFileSizeChanged }, received!.ToArray());
        Assert.Throws<ArgumentException>(() => file.SubscribeEvents(new[] { VirtualBoxGuestFileEventType.OnGuestFileRead, VirtualBoxGuestFileEventType.OnGuestFileRead }));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.SubscribeEvents(new[] { (VirtualBoxGuestFileEventType)999 }));
        Assert.Throws<ArgumentException>(() => file.SubscribeEvents(Array.Empty<VirtualBoxGuestFileEventType>()));
        file.Dispose();
    }

    [Fact]
    public void GuestFileEventSourceAndListenerAbiMatchesEverySupportedRelease()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IFile), typeof(VirtualBox.Interop.V6_1_4.IEventSource), typeof(VirtualBox.Interop.V6_1_4.IEvent), typeof(VirtualBox.Interop.V6_1_4.VBoxEventType));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IFile), typeof(VirtualBox.Interop.V7_0_6.IEventSource), typeof(VirtualBox.Interop.V7_0_6.IEvent), typeof(VirtualBox.Interop.V7_0_6.VBoxEventType));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IFile), typeof(VirtualBox.Interop.V7_1_8.IEventSource), typeof(VirtualBox.Interop.V7_1_8.IEvent), typeof(VirtualBox.Interop.V7_1_8.VBoxEventType));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IFile), typeof(VirtualBox.Interop.V7_2_24.IEventSource), typeof(VirtualBox.Interop.V7_2_24.IEvent), typeof(VirtualBox.Interop.V7_2_24.VBoxEventType));
    }

    private static void AssertRelease(Type file, Type eventSource, Type eventType, Type eventEnum)
    {
        AssertComMethod(file, "EventSource", typeof(IntPtr).MakeByRefType());
        AssertComMethod(eventSource, "CreateListener", typeof(IntPtr).MakeByRefType());
        AssertComMethod(eventSource, "RegisterListener", typeof(IntPtr), typeof(IntPtr), typeof(int));
        AssertComMethod(eventSource, "UnregisterListener", typeof(IntPtr));
        AssertComMethod(eventSource, "GetEvent", typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
        AssertComMethod(eventSource, "EventProcessed", typeof(IntPtr), typeof(IntPtr));
        AssertComMethod(eventType, "Type", eventEnum.MakeByRefType());
        Assert.Equal(87, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestFileStateChanged")));
        Assert.Equal(88, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestFileOffsetChanged")));
        Assert.Equal(89, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestFileRead")));
        Assert.Equal(90, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestFileWrite")));
        Assert.Equal(103, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestFileSizeChanged")));
    }

    private static void AssertComMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static VirtualBoxGuestFile CreateFile() => new(new Probe(), () => { }, (_, _) => Array.Empty<byte>(),
        (_, _) => 0, (_, _) => 0, () => 0, _ => { });

    private sealed class Probe : IDisposable
    {
        private readonly Action? _onDispose;
        public Probe(Action? onDispose = null) => _onDispose = onDispose;
        public void Dispose() => _onDispose?.Invoke();
    }
}

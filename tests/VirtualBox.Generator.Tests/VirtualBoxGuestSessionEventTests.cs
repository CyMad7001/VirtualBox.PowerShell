using System;
using System.Collections.Generic;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestSessionEventTests
{
    [Fact]
    public void GuestSessionEventSourceAbiMatchesEverySupportedRelease()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IEventSource), typeof(VirtualBox.Interop.V6_1_4.IEvent), typeof(VirtualBox.Interop.V6_1_4.VBoxEventType));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IEventSource), typeof(VirtualBox.Interop.V7_0_6.IEvent), typeof(VirtualBox.Interop.V7_0_6.VBoxEventType));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IEventSource), typeof(VirtualBox.Interop.V7_1_8.IEvent), typeof(VirtualBox.Interop.V7_1_8.VBoxEventType));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IEventSource), typeof(VirtualBox.Interop.V7_2_24.IEvent), typeof(VirtualBox.Interop.V7_2_24.VBoxEventType));
    }

    private static void AssertRelease(Type session, Type source, Type eventType, Type eventEnum)
    {
        AssertComMethod(session, "EventSource", typeof(IntPtr).MakeByRefType());
        AssertComMethod(source, "CreateListener", typeof(IntPtr).MakeByRefType());
        AssertComMethod(source, "RegisterListener", typeof(IntPtr), typeof(IntPtr), typeof(int));
        AssertComMethod(source, "UnregisterListener", typeof(IntPtr));
        AssertComMethod(source, "GetEvent", typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
        AssertComMethod(source, "EventProcessed", typeof(IntPtr), typeof(IntPtr));
        AssertComMethod(eventType, "Type", eventEnum.MakeByRefType());
        Assert.Equal(80, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestSessionStateChanged")));
        Assert.Equal(82, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessRegistered")));
        Assert.Equal(83, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessStateChanged")));
        Assert.Equal(84, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessInputNotify")));
        Assert.Equal(85, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestProcessOutput")));
    }

    private static void AssertComMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void SubscriptionWaitsForEventsAndDisposesListenerResourcesInOrder()
    {
        var calls = new List<string>();
        var subscription = new VirtualBoxGuestSessionEventSubscription(
            new Probe(() => calls.Add("source")), new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")), timeout => { calls.Add("wait:" + timeout); return new VirtualBoxGuestSessionEvent(VirtualBoxGuestSessionEventType.OnGuestProcessStateChanged); },
            () => calls.Add("unregister"));
        var value = subscription.WaitForEvent(250);
        Assert.Equal(VirtualBoxGuestSessionEventType.OnGuestProcessStateChanged, value!.Type);
        Assert.All(typeof(VirtualBoxGuestSessionEvent).GetProperties(), property => Assert.False(property.CanWrite));
        subscription.Dispose(); subscription.Dispose();
        Assert.Equal(new[] { "wait:250", "unregister", "pointer", "listener", "source" }, calls);
        Assert.Throws<ObjectDisposedException>(() => subscription.WaitForEvent());
    }

    [Fact]
    public void SubscriptionReturnsNullOnTimeoutAndRejectsComTimeoutOverflow()
    {
        var subscription = new VirtualBoxGuestSessionEventSubscription(new Probe(), new Probe(), new Probe(), _ => null, () => { });
        Assert.Null(subscription.WaitForEvent(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => subscription.WaitForEvent((uint)int.MaxValue + 1));
        subscription.Dispose();
    }

    [Fact]
    public void GuestSessionValidatesEventTypesAndDisposesSubscriptionsBeforeClosing()
    {
        var calls = new List<string>();
        var lease = new Probe(() => calls.Add("session-lease"));
        IReadOnlyCollection<VirtualBoxGuestSessionEventType>? selected = null;
        var subscription = new VirtualBoxGuestSessionEventSubscription(
            new Probe(() => calls.Add("source")), new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")), _ => null, () => calls.Add("unregister"));
        var session = new VirtualBoxGuestSession(lease, () => calls.Add("session-close"),
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            subscribeEvents: types => { selected = types.ToArray(); return subscription; });
        Assert.Same(subscription, session.SubscribeEvents());
        Assert.Equal(new[] { VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged, VirtualBoxGuestSessionEventType.OnGuestProcessRegistered, VirtualBoxGuestSessionEventType.OnGuestProcessStateChanged,
            VirtualBoxGuestSessionEventType.OnGuestProcessInputNotify, VirtualBoxGuestSessionEventType.OnGuestProcessOutput }, selected);
        Assert.Throws<ArgumentException>(() => session.SubscribeEvents(new[] { VirtualBoxGuestSessionEventType.OnGuestProcessOutput, VirtualBoxGuestSessionEventType.OnGuestProcessOutput }));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SubscribeEvents(new[] { (VirtualBoxGuestSessionEventType)999 }));
        Assert.Throws<ArgumentException>(() => session.SubscribeEvents(Array.Empty<VirtualBoxGuestSessionEventType>()));
        session.Dispose(); session.Dispose();
        Assert.Equal(new[] { "unregister", "pointer", "listener", "source", "session-close", "session-lease" }, calls);
        Assert.Throws<ObjectDisposedException>(() => session.SubscribeEvents());
    }

    private sealed class Probe : IDisposable
    {
        private readonly Action? _dispose;
        public Probe(Action? dispose = null) => _dispose = dispose;
        public void Dispose() => _dispose?.Invoke();
    }
}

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
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IEventSource), typeof(VirtualBox.Interop.V6_1_4.IEvent), typeof(VirtualBox.Interop.V6_1_4.VBoxEventType), typeof(VirtualBox.Interop.V6_1_4.IGuestSessionEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestSessionRegisteredEvent), typeof(VirtualBox.Interop.V6_1_4.IGuestSessionStateChangedEvent), typeof(VirtualBox.Interop.V6_1_4.GuestSessionStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IEventSource), typeof(VirtualBox.Interop.V7_0_6.IEvent), typeof(VirtualBox.Interop.V7_0_6.VBoxEventType), typeof(VirtualBox.Interop.V7_0_6.IGuestSessionEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestSessionRegisteredEvent), typeof(VirtualBox.Interop.V7_0_6.IGuestSessionStateChangedEvent), typeof(VirtualBox.Interop.V7_0_6.GuestSessionStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IEventSource), typeof(VirtualBox.Interop.V7_1_8.IEvent), typeof(VirtualBox.Interop.V7_1_8.VBoxEventType), typeof(VirtualBox.Interop.V7_1_8.IGuestSessionEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestSessionRegisteredEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestSessionStateChangedEvent), typeof(VirtualBox.Interop.V7_1_8.GuestSessionStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IEventSource), typeof(VirtualBox.Interop.V7_2_24.IEvent), typeof(VirtualBox.Interop.V7_2_24.VBoxEventType), typeof(VirtualBox.Interop.V7_2_24.IGuestSessionEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestSessionRegisteredEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestSessionStateChangedEvent), typeof(VirtualBox.Interop.V7_2_24.GuestSessionStatus));
    }

    private static void AssertRelease(Type session, Type source, Type eventType, Type eventEnum,
        Type sessionEvent, Type registeredEvent, Type stateChangedEvent, Type sessionStatus)
    {
        Assert.Equal(new Guid("b9acd33f-647d-45ac-8fe9-f49b3183ba37"), sessionEvent.GUID);
        Assert.Equal(new Guid("b79de686-eabd-4fa6-960a-f1756c99ea1c"), registeredEvent.GUID);
        Assert.Equal(new Guid("327e3c00-ee61-462f-aed3-0dff6cbf9904"), stateChangedEvent.GUID);
        AssertComMethod(session, "Id", typeof(uint).MakeByRefType());
        AssertComMethod(sessionEvent, "Session", typeof(IntPtr).MakeByRefType());
        AssertComMethod(registeredEvent, "Registered", typeof(int).MakeByRefType());
        AssertComMethod(stateChangedEvent, "Id", typeof(uint).MakeByRefType());
        AssertComMethod(stateChangedEvent, "Status", sessionStatus.MakeByRefType());
        AssertComMethod(stateChangedEvent, "Error", typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "EventSource", typeof(IntPtr).MakeByRefType());
        AssertComMethod(source, "CreateListener", typeof(IntPtr).MakeByRefType());
        AssertComMethod(source, "RegisterListener", typeof(IntPtr), typeof(IntPtr), typeof(int));
        AssertComMethod(source, "UnregisterListener", typeof(IntPtr));
        AssertComMethod(source, "GetEvent", typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
        AssertComMethod(source, "EventProcessed", typeof(IntPtr), typeof(IntPtr));
        AssertComMethod(eventType, "Type", eventEnum.MakeByRefType());
        Assert.Equal(80, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestSessionStateChanged")));
        Assert.Equal(81, Convert.ToInt32(Enum.Parse(eventEnum, "OnGuestSessionRegistered")));
        Assert.Equal(80, (int)VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged);
        Assert.Equal(81, (int)VirtualBoxGuestSessionEventType.OnGuestSessionRegistered);
        Assert.False(Enum.IsDefined(typeof(VirtualBoxGuestSessionEventType), 82));
    }

    private static void AssertComMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void SessionEventPayloadPreservesRegistrationAndStateChangeDetails()
    {
        var registered = new VirtualBoxGuestSessionEvent(VirtualBoxGuestSessionEventType.OnGuestSessionRegistered,
            sessionId: 42, registered: true);
        Assert.Equal((uint?)42, registered.SessionId);
        Assert.Equal((bool?)true, registered.Registered);
        Assert.Null(registered.Status);

        var error = new VirtualBoxErrorInfo(unchecked((int)0x80004005), 5,
            "{327e3c00-ee61-462f-aed3-0dff6cbf9904}", "VBoxGuest", "session failed", null);
        var state = new VirtualBoxGuestSessionEvent(VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged,
            sessionId: 42, status: 800, error: error);
        Assert.Equal((uint?)42, state.SessionId);
        Assert.Equal((int?)800, state.Status);
        Assert.Same(error, state.Error);
        Assert.Equal("session failed", state.ErrorMessage);
    }

    [Fact]
    public void SubscriptionWaitsForEventsAndDisposesListenerResourcesInOrder()
    {
        var calls = new List<string>();
        var subscription = new VirtualBoxGuestSessionEventSubscription(
            new Probe(() => calls.Add("source")), new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")), timeout => { calls.Add("wait:" + timeout); return new VirtualBoxGuestSessionEvent(VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged); },
            () => calls.Add("unregister"));
        var value = subscription.WaitForEvent(250);
        Assert.Equal(VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged, value!.Type);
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
        Assert.Equal(new[] { VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged, VirtualBoxGuestSessionEventType.OnGuestSessionRegistered }, selected);
        Assert.Throws<ArgumentException>(() => session.SubscribeEvents(new[] { VirtualBoxGuestSessionEventType.OnGuestSessionRegistered, VirtualBoxGuestSessionEventType.OnGuestSessionRegistered }));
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

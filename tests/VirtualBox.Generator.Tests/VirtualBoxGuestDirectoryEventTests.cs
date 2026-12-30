using System;
using System.Collections.Generic;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestDirectoryEventTests
{
    [Fact]
    public void DirectoryEventSourceIsAvailableOnlyInSupportedReleaseContracts()
    {
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IDirectory).GetMethod("EventSource", new[] { typeof(IntPtr).MakeByRefType() }));
        Assert.Null(typeof(VirtualBox.Interop.V7_0_6.IDirectory).GetMethod("EventSource", new[] { typeof(IntPtr).MakeByRefType() }));
        AssertEventSource(typeof(VirtualBox.Interop.V7_1_8.IDirectory));
        AssertEventSource(typeof(VirtualBox.Interop.V7_2_24.IDirectory));
        AssertDirectoryEventTypes(typeof(VirtualBox.Interop.V7_1_8.VBoxEventType));
        AssertDirectoryEventTypes(typeof(VirtualBox.Interop.V7_2_24.VBoxEventType));
        AssertMethod(typeof(VirtualBox.Interop.V7_1_8.IEvent), "Type", typeof(VirtualBox.Interop.V7_1_8.VBoxEventType).MakeByRefType());
        AssertMethod(typeof(VirtualBox.Interop.V7_2_24.IEvent), "Type", typeof(VirtualBox.Interop.V7_2_24.VBoxEventType).MakeByRefType());
        AssertDirectoryEventInterfaces(typeof(VirtualBox.Interop.V7_1_8.IGuestDirectoryEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestDirectoryRegisteredEvent), typeof(VirtualBox.Interop.V7_1_8.IGuestDirectoryStateChangedEvent), typeof(VirtualBox.Interop.V7_1_8.DirectoryStatus), typeof(VirtualBox.Interop.V7_1_8.IGuestDirectoryReadEvent));
        AssertDirectoryEventInterfaces(typeof(VirtualBox.Interop.V7_2_24.IGuestDirectoryEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestDirectoryRegisteredEvent), typeof(VirtualBox.Interop.V7_2_24.IGuestDirectoryStateChangedEvent), typeof(VirtualBox.Interop.V7_2_24.DirectoryStatus), typeof(VirtualBox.Interop.V7_2_24.IGuestDirectoryReadEvent));
    }

    private static void AssertEventSource(Type directory)
    {
        var method = directory.GetMethod("EventSource", new[] { typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertDirectoryEventTypes(Type eventType)
    {
        Assert.Equal(119, Convert.ToInt32(Enum.Parse(eventType, "OnGuestDirectoryRegistered")));
        Assert.Equal(120, Convert.ToInt32(Enum.Parse(eventType, "OnGuestDirectoryStateChanged")));
        Assert.Equal(121, Convert.ToInt32(Enum.Parse(eventType, "OnGuestDirectoryRead")));
    }

    private static void AssertDirectoryEventInterfaces(Type directoryEvent, Type registeredEvent, Type stateEvent, Type directoryStatus, Type readEvent)
    {
        Assert.Equal(new Guid("02b69798-7cc2-4005-ac57-1ad7ff7a0997"), directoryEvent.GUID);
        Assert.Equal(new Guid("926baa39-cfc9-462e-a1a1-c439e28f7f89"), registeredEvent.GUID);
        Assert.Equal(new Guid("c32bce60-d69d-4eb7-a02a-411ecbab6a18"), stateEvent.GUID);
        Assert.Equal(new Guid("4e774bbe-5285-4517-8d34-21260633c513"), readEvent.GUID);
        AssertMethod(directoryEvent, "Directory", typeof(IntPtr).MakeByRefType());
        AssertMethod(registeredEvent, "Registered", typeof(int).MakeByRefType());
        AssertMethod(stateEvent, "Status", directoryStatus.MakeByRefType());
        AssertMethod(stateEvent, "Error", typeof(IntPtr).MakeByRefType());
        foreach (var name in new[] { "Path", "ObjInfo", "Owner", "Groups" })
            AssertMethod(readEvent, name, typeof(IntPtr).MakeByRefType());
    }

    private static void AssertMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void DirectoryEventPayloadIsImmutableAndPreservesEventSpecificFields()
    {
        var metadata = new VirtualBoxGuestFileInformation("report.txt", VirtualBoxGuestFileSystemObjectType.File,
            "rw-r--r--", 64, 4096, 1, 2, 3, 4, 1000, "root", 1000, "root", 99, 1, 1, 0, 2, 0);
        var groups = "primary-group";
        var read = new VirtualBoxGuestDirectoryEvent(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead,
            path: "/tmp/report.txt", objectInformation: metadata, owner: "root", groups: groups);
        Assert.Equal("/tmp/report.txt", read.Path);
        Assert.Same(metadata, read.ObjectInformation);
        Assert.Equal("root", read.Owner);
        Assert.Equal("primary-group", read.Groups);

        var registered = new VirtualBoxGuestDirectoryEvent(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRegistered,
            registered: true);
        Assert.Equal((bool?)true, registered.Registered);
        var errorInfo = new VirtualBoxErrorInfo(unchecked((int)0x80004005), 23,
            "{c32bce60-d69d-4eb7-a02a-411ecbab6a18}", "VBoxGuest", "guest directory failed", null);
        var state = new VirtualBoxGuestDirectoryEvent(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryStateChanged,
            status: 800, error: errorInfo);
        Assert.Equal((int?)800, state.Status);
        Assert.Same(errorInfo, state.Error);
        Assert.Equal("guest directory failed", state.ErrorMessage);
        Assert.Null(state.Path);
    }

    [Fact]
    public void DirectorySubscriptionDefaultsToAllCategoriesAndDisposesBeforeDirectoryClose()
    {
        var calls = new List<string>();
        IReadOnlyCollection<VirtualBoxGuestDirectoryEventType>? selected = null;
        var subscription = new VirtualBoxGuestDirectoryEventSubscription(
            new Probe(() => calls.Add("source")), new Probe(() => calls.Add("listener")),
            new Probe(() => calls.Add("pointer")), _ => new VirtualBoxGuestDirectoryEvent(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead),
            () => calls.Add("unregister"));
        var directory = new VirtualBoxGuestDirectory(new Probe(() => calls.Add("lease")), "/tmp", "*",
            () => null, () => calls.Add("rewind"), () => calls.Add("close"),
            types => { selected = types.ToArray(); return subscription; });

        Assert.Same(subscription, directory.SubscribeEvents());
        Assert.Equal(new[] { VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRegistered,
            VirtualBoxGuestDirectoryEventType.OnGuestDirectoryStateChanged, VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead }, selected);
        Assert.Equal(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead, subscription.WaitForEvent(100)!.Type);
        directory.Dispose(); directory.Dispose();
        Assert.Equal(new[] { "unregister", "pointer", "listener", "source", "close", "lease" }, calls);
        Assert.Throws<ObjectDisposedException>(() => directory.SubscribeEvents());
        Assert.Throws<ObjectDisposedException>(() => subscription.WaitForEvent());
    }

    [Fact]
    public void DirectorySubscriptionValidatesCategoriesAndRejectsUnsupportedSdk()
    {
        var unsupported = new VirtualBoxGuestDirectory(new Probe(), "/tmp", "*", () => null, () => { }, () => { });
        Assert.Throws<NotSupportedException>(() => unsupported.SubscribeEvents()); unsupported.Dispose();

        var directory = new VirtualBoxGuestDirectory(new Probe(), "/tmp", "*", () => null, () => { }, () => { },
            _ => new VirtualBoxGuestDirectoryEventSubscription(new Probe(), new Probe(), new Probe(), _ => null, () => { }));
        Assert.Throws<ArgumentException>(() => directory.SubscribeEvents(Array.Empty<VirtualBoxGuestDirectoryEventType>()));
        Assert.Throws<ArgumentException>(() => directory.SubscribeEvents(new[] { VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead, VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead }));
        Assert.Throws<ArgumentOutOfRangeException>(() => directory.SubscribeEvents(new[] { (VirtualBoxGuestDirectoryEventType)999 }));
        var subscription = directory.SubscribeEvents(new[] { VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead });
        directory.Dispose();
        Assert.Throws<ArgumentOutOfRangeException>(() => subscription.WaitForEvent((uint)int.MaxValue + 1));
    }

    private sealed class Probe : IDisposable
    {
        private readonly Action? _dispose;
        public Probe(Action? dispose = null) => _dispose = dispose;
        public void Dispose() => _dispose?.Invoke();
    }
}

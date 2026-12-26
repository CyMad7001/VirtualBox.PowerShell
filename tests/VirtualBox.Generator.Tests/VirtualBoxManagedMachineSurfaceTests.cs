using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedMachineSurfaceTests
{
    [Fact]
    public void MachineExposesCommonManagedConfigurationProperties()
    {
        var properties = typeof(VirtualBoxMachine).GetProperties().Select(property => property.Name).ToArray();
        Assert.Contains("SettingsFilePath", properties);
        Assert.Contains("SnapshotFolder", properties);
        Assert.Contains("CPUExecutionCap", properties);
        var methods = typeof(VirtualBoxMachine).GetMethods().Select(method => method.Name).ToArray();
        Assert.Contains("GetConfigurationInfo", methods);
        var getInterface = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetInterface))!;
        Assert.True(getInterface.IsGenericMethodDefinition);
        Assert.Equal(typeof(ComObjectLease<>), getInterface.ReturnType.GetGenericTypeDefinition());
        Assert.True((getInterface.GetGenericArguments()[0].GenericParameterAttributes & System.Reflection.GenericParameterAttributes.ReferenceTypeConstraint) != 0);
        Assert.Contains("GetExtraData", methods);
        Assert.Contains("GetExtraDataKeys", methods);
        Assert.Contains("GetGroups", methods);
        Assert.Contains("GetCurrentSnapshotInfo", methods);
        Assert.Contains("FindSnapshotInfo", methods);
        Assert.Contains("RestoreSnapshot", methods);
        Assert.Contains("GetGuestProperty", methods);
        Assert.Contains("GetGuestProperties", methods);
        Assert.Contains("SetGuestProperty", methods);
        Assert.Contains("DeleteGuestProperty", methods);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxGuestProperty>), typeof(VirtualBoxMachine).GetMethod("GetGuestProperties")!.ReturnType);
        Assert.Equal(typeof(VirtualBoxGuestProperty), typeof(VirtualBoxMachine).GetMethod("GetGuestProperty")!.ReturnType);
        Assert.Equal(new[] { "Name", "Value", "TimeStamp", "Flags" }, typeof(VirtualBoxGuestProperty).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(VirtualBoxProgress), typeof(VirtualBoxMachine).GetMethod("RestoreSnapshot")!.ReturnType);
        Assert.Equal(typeof(VirtualBoxSnapshot), typeof(VirtualBoxMachine).GetMethod("FindSnapshotInfo")!.ReturnType);
        Assert.Equal(typeof(VirtualBoxSnapshot), typeof(VirtualBoxMachine).GetMethod("GetCurrentSnapshotInfo")!.ReturnType);
        Assert.Equal(new[] { "Id", "Name", "Description", "TimeStamp", "ChildrenCount", "IsOnline", "Children" }, typeof(VirtualBoxSnapshot).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "Id", "Name", "Description", "TimeStamp", "ChildrenCount", "IsOnline" }, typeof(VirtualBoxSnapshotInfo).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(string), typeof(VirtualBoxMachine).GetMethod("GetExtraData")!.ReturnType);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<string>), typeof(VirtualBoxMachine).GetMethod("GetExtraDataKeys")!.ReturnType);
        Assert.Equal(new[] { "HardwareVersion", "HardwareUUID", "MemoryBalloonSize", "CPUHotPlugEnabled", "PageFusionEnabled", "CPUIDPortabilityLevel", "SnapshotCount", "LastStateChange", "StateFilePath", "LogFolder" },
            typeof(VirtualBoxMachineConfiguration).GetProperties().Select(property => property.Name).ToArray());
    }
}

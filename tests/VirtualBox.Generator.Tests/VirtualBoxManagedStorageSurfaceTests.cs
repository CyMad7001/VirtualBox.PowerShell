using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedStorageSurfaceTests
{
    [Fact]
    public void MachineExposesManagedStorageInventoryMethods()
    {
        Assert.NotNull(typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetStorageControllers)));
        Assert.NotNull(typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetMediumAttachments)));
        var getInterface = typeof(VirtualBoxMedium).GetMethod(nameof(VirtualBoxMedium.GetInterface));
        Assert.NotNull(getInterface);
        Assert.True(getInterface.IsGenericMethodDefinition);
        Assert.Equal(typeof(ComObjectLease<>), getInterface.ReturnType.GetGenericTypeDefinition());
    }

    [Fact]
    public void StorageSnapshotsExposeReleaseNeutralProperties()
    {
        var controllerProperties = typeof(VirtualBoxStorageController).GetProperties().Select(property => property.Name).ToArray();
        Assert.Contains("Name", controllerProperties);
        Assert.Contains("Bus", controllerProperties);
        Assert.Contains("ControllerType", controllerProperties);
        Assert.Contains("PortCount", controllerProperties);
        Assert.Contains("MaxPortCount", controllerProperties);
        Assert.Contains("Instance", controllerProperties);
        Assert.Contains("UseHostIOCache", controllerProperties);
        Assert.Contains("Bootable", controllerProperties);
        Assert.Contains("Bootable", controllerProperties);

        var attachmentProperties = typeof(VirtualBoxMediumAttachment).GetProperties().Select(property => property.Name).ToArray();
        Assert.Contains("Controller", attachmentProperties);
        Assert.Contains("Port", attachmentProperties);
        Assert.Contains("Device", attachmentProperties);
        Assert.Contains("DeviceType", attachmentProperties);
        Assert.Contains("Passthrough", attachmentProperties);
        Assert.Contains("MediumLocation", attachmentProperties);
        Assert.Contains("MediumId", attachmentProperties);
        Assert.Contains("MediumName", attachmentProperties);
        Assert.Contains("MediumFormat", attachmentProperties);
        Assert.Contains("MediumState", attachmentProperties);
        Assert.Contains("MediumType", attachmentProperties);
    }
}

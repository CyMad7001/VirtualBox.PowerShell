using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxConnectionTests
{
    [Theory]
    [InlineData("6.1.4", "VirtualBox.Interop.V6_1_4")]
    [InlineData("7.0.6", "VirtualBox.Interop.V7_0_6")]
    [InlineData("7.1.8", "VirtualBox.Interop.V7_1_8")]
    [InlineData("7.2.4", "VirtualBox.Interop.V7_2_24")]
    [InlineData("7.2.24", "VirtualBox.Interop.V7_2_24")]
    [InlineData("7.2.24r175303", "VirtualBox.Interop.V7_2_24")]
    public void RuntimeAdapterFactory_RegistersEverySupportedReleaseFamily(string version, string expectedNamespace)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(version);

        Assert.Equal(expectedNamespace, profile.InteropNamespace);
        Assert.True(VirtualBoxRuntimeAdapterFactory.Supports(profile));
    }

    [Theory]
    [InlineData(nameof(VirtualBoxConnection.GetRootInterface))]
    [InlineData(nameof(VirtualBoxConnection.GetHostInterface))]
    [InlineData(nameof(VirtualBoxConnection.GetSystemPropertiesInterface))]
    public void TypedInterfaceAccessorsExposeGenericDisposableLeases(string methodName)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);

        Assert.NotNull(method);
        Assert.True(method.IsGenericMethodDefinition);
        Assert.Equal(typeof(ComObjectLease<>), method.ReturnType.GetGenericTypeDefinition());
        Assert.Equal(
            GenericParameterAttributes.ReferenceTypeConstraint,
            method.GetGenericArguments()[0].GenericParameterAttributes &
                GenericParameterAttributes.ReferenceTypeConstraint);
    }

    [Fact]
    public void GetRootInterface_ExposesGenericDisposableTypedLease()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(
            nameof(VirtualBoxConnection.GetRootInterface),
            BindingFlags.Instance | BindingFlags.Public);

        Assert.NotNull(method);
        Assert.True(method.IsGenericMethodDefinition);
        Assert.Equal(typeof(ComObjectLease<>), method.ReturnType.GetGenericTypeDefinition());
        Assert.Equal(
            GenericParameterAttributes.ReferenceTypeConstraint,
            method.GetGenericArguments()[0].GenericParameterAttributes &
                GenericParameterAttributes.ReferenceTypeConstraint);
    }

    [Fact]
    public void HostOnlyNetworkLifecycleMethodsExposeOwnedProgressContracts()
    {
        var create = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.CreateHostOnlyNetworkInterface));
        Assert.NotNull(create);
        Assert.Equal(typeof(VirtualBoxHostOnlyNetworkInterfaceCreation), create!.ReturnType);
        Assert.Empty(create.GetParameters());

        var remove = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.RemoveHostOnlyNetworkInterface));
        Assert.NotNull(remove);
        Assert.Equal(typeof(VirtualBoxProgress), remove!.ReturnType);
        Assert.Equal(typeof(string), remove.GetParameters()[0].ParameterType);

        Assert.Equal(typeof(string), typeof(VirtualBoxHostOnlyNetworkInterfaceCreation).GetProperty(nameof(VirtualBoxHostOnlyNetworkInterfaceCreation.InterfaceId))!.PropertyType);
        Assert.Equal(typeof(VirtualBoxProgress), typeof(VirtualBoxHostOnlyNetworkInterfaceCreation).GetProperty(nameof(VirtualBoxHostOnlyNetworkInterfaceCreation.Progress))!.PropertyType);
        Assert.True(typeof(IDisposable).IsAssignableFrom(typeof(VirtualBoxHostOnlyNetworkInterfaceCreation)));
    }

    [Fact]
    public void CreateMediumExposesFormatLocationAccessAndDeviceType()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.CreateMedium));
        Assert.NotNull(method);
        Assert.Equal(typeof(VirtualBoxMedium), method!.ReturnType);
        var parameters = method.GetParameters();
        Assert.Equal(new[] { "format", "location", "accessMode", "deviceType" },
            System.Linq.Enumerable.Select(parameters, parameter => parameter.Name));
        Assert.Equal(typeof(string), parameters[0].ParameterType);
        Assert.Equal(typeof(string), parameters[1].ParameterType);
        Assert.Equal(typeof(VirtualBoxAccessMode), parameters[2].ParameterType);
        Assert.Equal(typeof(VirtualBoxDeviceType), parameters[3].ParameterType);
    }

    [Fact]
    public void GetMediaReturnsDisposableMediumCollection()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetMedia));
        Assert.NotNull(method);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxMedium>), method!.ReturnType);
        Assert.Equal(typeof(VirtualBoxDeviceType?), method.GetParameters()[0].ParameterType);
    }

    [Fact]
    public void FindMediumReturnsNullableBorrowedMediumHandle()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.FindMedium));
        Assert.NotNull(method);
        Assert.Equal(typeof(VirtualBoxMedium), method!.ReturnType);
        Assert.Equal(typeof(string), method.GetParameters()[0].ParameterType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FindMediumRejectsBlankIdBeforeComAccess(string? id)
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.FindMedium(id!));
    }

    [Fact]
    public void GetMediaRejectsDisposedConnectionBeforeReleaseProfileDispatch()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ObjectDisposedException>(() => connection.GetMedia(VirtualBoxDeviceType.HardDisk));
    }

    [Fact]
    public void GetMediaRejectsUnknownDeviceTypeBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMedia((VirtualBoxDeviceType)999));
    }
    [Fact]
    public void SetDhcpServerEnabled_ExposesNetworkNameAndBoolean()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.SetDhcpServerEnabled));
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(new[] { typeof(string), typeof(bool) }, System.Linq.Enumerable.Select(method.GetParameters(), p => p.ParameterType));
    }

    [Fact]
    public void SetDhcpServerConfiguration_ExposesFourAddressValues()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.SetDhcpServerConfiguration));
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(5, method.GetParameters().Length);
        Assert.All(method.GetParameters(), p => Assert.Equal(typeof(string), p.ParameterType));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SetDhcpServerEnabled_RejectsBlankNetworkNameBeforeComAccess(string? networkName)
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.SetDhcpServerEnabled(networkName!, true));
    }

    [Fact]
    public void SetDhcpServerConfiguration_RejectsMissingAddressBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.SetDhcpServerConfiguration("HostOnlyNetwork", "", "255.255.255.0", "192.168.56.100", "192.168.56.200"));
    }

    [Fact]
    public void DhcpServerLifecycleMethodsExposeExpectedSignatures()
    {
        AssertMethod(nameof(VirtualBoxConnection.CreateDhcpServer), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.RemoveDhcpServer), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.StartDhcpServer), typeof(string), typeof(string), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.StopDhcpServer), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.RestartDhcpServer), typeof(string));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DhcpServerLifecycleMethodsRejectBlankNetworkNameBeforeComAccess(string? networkName)
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.CreateDhcpServer(networkName!));
        Assert.Throws<ArgumentException>(() => connection.RemoveDhcpServer(networkName!));
        Assert.Throws<ArgumentException>(() => connection.StartDhcpServer(networkName!, "host", "netflt"));
        Assert.Throws<ArgumentException>(() => connection.StopDhcpServer(networkName!));
        Assert.Throws<ArgumentException>(() => connection.RestartDhcpServer(networkName!));
    }

    [Theory]
    [InlineData(null, "netflt")]
    [InlineData("", "netflt")]
    [InlineData("host", null)]
    [InlineData("host", "")]
    public void StartDhcpServerRejectsBlankTrunkValuesBeforeComAccess(string? trunkName, string? trunkType)
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.StartDhcpServer("HostOnlyNetwork", trunkName!, trunkType!));
    }

    [Fact]
    public void HostProcessorCapabilityMethodsExposeVersionNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.GetHostProcessorSpeed), typeof(uint), typeof(uint));
        AssertTypedMethod(nameof(VirtualBoxConnection.IsHostProcessorFeatureSupported), typeof(bool), typeof(VirtualBoxProcessorFeature));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetHostProcessorDescription), typeof(string), typeof(uint));
        AssertTypedMethod(nameof(VirtualBoxConnection.GenerateHostMacAddress), typeof(string));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetHostUtcTime), typeof(DateTimeOffset));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetHostArchitecture), typeof(VirtualBoxHostPlatformArchitecture));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetHostProcessorCpuidLeaf), typeof(VirtualBoxHostCpuIdLeaf), typeof(uint), typeof(uint), typeof(uint));
        AssertTypedMethod(nameof(VirtualBoxConnection.IsHostExecutionEngineSupported), typeof(bool), typeof(VirtualBoxCpuArchitecture), typeof(VirtualBoxVmExecutionEngine));
    }

    [Fact]
    public void HostUsbDeviceFindersExposeReleaseNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostUsbDeviceById), typeof(VirtualBoxHostUsbDevice), typeof(string));
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostUsbDeviceByAddress), typeof(VirtualBoxHostUsbDevice), typeof(string));
    }

    [Fact]
    public void HostUsbDeviceFindersRejectBlankKeysBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.FindHostUsbDeviceById(null!));
        Assert.Throws<ArgumentException>(() => connection.FindHostUsbDeviceById(" "));
        Assert.Throws<ArgumentException>(() => connection.FindHostUsbDeviceByAddress(null!));
        Assert.Throws<ArgumentException>(() => connection.FindHostUsbDeviceByAddress(" "));
    }

    [Fact]
    public void HostNetworkInterfaceFindersExposeReleaseNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostNetworkInterfaceByName), typeof(VirtualBoxHostNetworkInterface), typeof(string));
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostNetworkInterfaceById), typeof(VirtualBoxHostNetworkInterface), typeof(string));
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostNetworkInterfacesOfType), typeof(IReadOnlyList<VirtualBoxHostNetworkInterface>), typeof(VirtualBoxHostNetworkInterfaceType));
    }

    [Fact]
    public void HostNetworkInterfaceFindersRejectInvalidArgumentsBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.FindHostNetworkInterfaceByName(null!));
        Assert.Throws<ArgumentException>(() => connection.FindHostNetworkInterfaceByName(" "));
        Assert.Throws<ArgumentException>(() => connection.FindHostNetworkInterfaceById(null!));
        Assert.Throws<ArgumentException>(() => connection.FindHostNetworkInterfaceById(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.FindHostNetworkInterfacesOfType(VirtualBoxHostNetworkInterfaceType.Invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.FindHostNetworkInterfacesOfType((VirtualBoxHostNetworkInterfaceType)99));
    }

    [Fact]
    public void HostDvdAndFloppyFindersExposeReleaseNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostDVDDrive), typeof(VirtualBoxMedium), typeof(string));
        AssertTypedMethod(nameof(VirtualBoxConnection.FindHostFloppyDrive), typeof(VirtualBoxMedium), typeof(string));
    }

    [Fact]
    public void HostDvdAndFloppyFindersRejectBlankNamesBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.FindHostDVDDrive(null!));
        Assert.Throws<ArgumentException>(() => connection.FindHostDVDDrive(" "));
        Assert.Throws<ArgumentException>(() => connection.FindHostFloppyDrive(null!));
        Assert.Throws<ArgumentException>(() => connection.FindHostFloppyDrive(" "));
    }

    [Fact]
    public void HostAudioDevicePropertyQueryExposesAReleaseNeutralManagedSignature()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.GetHostAudioDeviceProperty), typeof(string), typeof(string), typeof(string));
    }

    [Fact]
    public void HostAudioDevicePropertyQueryRejectsMissingArgumentsBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.GetHostAudioDeviceProperty(null!, "backend-key"));
        Assert.Throws<ArgumentException>(() => connection.GetHostAudioDeviceProperty("audio-device-id", null!));
        Assert.Throws<ArgumentException>(() => connection.GetHostAudioDeviceProperty(" ", "backend-key"));
        Assert.Throws<ArgumentException>(() => connection.GetHostAudioDeviceProperty("audio-device-id", " "));
    }

    [Fact]
    public void HostProcessorFeatureQueryRejectsUnknownValuesBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.IsHostProcessorFeatureSupported((VirtualBoxProcessorFeature)999));
    }

    [Fact]
    public void HostExecutionEngineQueryRejectsUnknownValuesBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.IsHostExecutionEngineSupported((VirtualBoxCpuArchitecture)999, VirtualBoxVmExecutionEngine.Default));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.IsHostExecutionEngineSupported(VirtualBoxCpuArchitecture.Any, (VirtualBoxVmExecutionEngine)999));
    }

    [Fact]
    public void NetworkAndUsbCapabilityQueriesExposeReleaseNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMaxNetworkAdapters), typeof(uint), typeof(VirtualBoxChipsetType));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMaxNetworkAdaptersOfType), typeof(uint), typeof(VirtualBoxChipsetType), typeof(VirtualBoxNetworkAttachmentType));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMaxInstancesOfUsbControllerType), typeof(uint), typeof(VirtualBoxChipsetType), typeof(VirtualBoxUsbControllerType));
    }

    [Fact]
    public void NetworkAndUsbCapabilityQueriesRejectUnknownValuesBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxNetworkAdapters((VirtualBoxChipsetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxNetworkAdaptersOfType(VirtualBoxChipsetType.ICH9, (VirtualBoxNetworkAttachmentType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxInstancesOfUsbControllerType(VirtualBoxChipsetType.ICH9, (VirtualBoxUsbControllerType)999));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    public void ArmChipsetCapabilityQueriesRejectLegacyReleaseFamilies(string version)
    {
        var connection = CreateUninitializedConnection(version);
        Assert.Throws<NotSupportedException>(() => connection.GetMaxNetworkAdapters(VirtualBoxChipsetType.ARMv8Virtual));
        Assert.Throws<NotSupportedException>(() => connection.GetMaxInstancesOfUsbControllerType(VirtualBoxChipsetType.ARMv8Virtual, VirtualBoxUsbControllerType.XHCI));
    }

    [Fact]
    public void HostOnlyNetworkAttachmentQueryRejectsVirtualBox61BeforeComAccess()
    {
        var connection = CreateUninitializedConnection("6.1.4");
        Assert.Throws<NotSupportedException>(() => connection.GetMaxNetworkAdaptersOfType(VirtualBoxChipsetType.ICH9, VirtualBoxNetworkAttachmentType.HostOnlyNetwork));
    }

    [Fact]
    public void StorageCapabilityQueriesExposeReleaseNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMaxDevicesPerPortForStorageBus), typeof(uint), typeof(VirtualBoxStorageBus));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMinPortCountForStorageBus), typeof(uint), typeof(VirtualBoxStorageBus));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMaxPortCountForStorageBus), typeof(uint), typeof(VirtualBoxStorageBus));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetMaxInstancesOfStorageBus), typeof(uint), typeof(VirtualBoxChipsetType), typeof(VirtualBoxStorageBus));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetDeviceTypesForStorageBus), typeof(IReadOnlyList<VirtualBoxDeviceType>), typeof(VirtualBoxStorageBus));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetStorageBusForStorageControllerType), typeof(VirtualBoxStorageBus), typeof(VirtualBoxStorageControllerType));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetStorageControllerTypesForStorageBus), typeof(IReadOnlyList<VirtualBoxStorageControllerType>), typeof(VirtualBoxStorageBus));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetDefaultIoCacheSettingForStorageController), typeof(bool), typeof(VirtualBoxStorageControllerType));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetStorageControllerHotplugCapable), typeof(bool), typeof(VirtualBoxStorageControllerType));
    }

    [Fact]
    public void StorageCapabilityQueriesRejectUnknownEnumValuesBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxDevicesPerPortForStorageBus((VirtualBoxStorageBus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMinPortCountForStorageBus((VirtualBoxStorageBus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxPortCountForStorageBus((VirtualBoxStorageBus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxInstancesOfStorageBus(VirtualBoxChipsetType.ICH9, (VirtualBoxStorageBus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetMaxInstancesOfStorageBus((VirtualBoxChipsetType)999, VirtualBoxStorageBus.SATA));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetDeviceTypesForStorageBus((VirtualBoxStorageBus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetStorageBusForStorageControllerType((VirtualBoxStorageControllerType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetStorageControllerTypesForStorageBus((VirtualBoxStorageBus)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetDefaultIoCacheSettingForStorageController((VirtualBoxStorageControllerType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetStorageControllerHotplugCapable((VirtualBoxStorageControllerType)999));
    }

    [Theory]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void RemovedStorageBusMappingQueriesThrowNotSupportedOnLaterReleases(string version)
    {
        var connection = CreateUninitializedConnection(version);
        Assert.Throws<NotSupportedException>(() => connection.GetStorageBusForStorageControllerType(VirtualBoxStorageControllerType.IntelAhci));
        Assert.Throws<NotSupportedException>(() => connection.GetStorageControllerTypesForStorageBus(VirtualBoxStorageBus.SATA));
    }

    [Fact]
    public void CpuProfileAndExecutionEngineQueriesExposeReleaseNeutralManagedSignatures()
    {
        AssertTypedMethod(nameof(VirtualBoxConnection.GetCpuProfiles), typeof(IReadOnlyList<VirtualBoxCpuProfile>), typeof(VirtualBoxCpuArchitecture), typeof(string));
        AssertTypedMethod(nameof(VirtualBoxConnection.GetExecutionEnginesForVmCpuArchitecture), typeof(IReadOnlyList<VirtualBoxVmExecutionEngine>), typeof(VirtualBoxCpuArchitecture));
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetCpuProfiles))!;
        Assert.Equal("*", method.GetParameters()[1].DefaultValue);
    }

    [Fact]
    public void CpuProfileAndExecutionEngineQueriesRejectUnknownArchitecturesBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetCpuProfiles((VirtualBoxCpuArchitecture)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.GetExecutionEnginesForVmCpuArchitecture((VirtualBoxCpuArchitecture)999));
        Assert.Throws<ArgumentNullException>(() => connection.GetCpuProfiles(VirtualBoxCpuArchitecture.AMD64, null!));
    }

    [Fact]
    public void CpuProfileQueriesAreUnavailableInVirtualBox61()
    {
        var connection = CreateUninitializedConnection("6.1.4");
        Assert.Throws<NotSupportedException>(() => connection.GetCpuProfiles(VirtualBoxCpuArchitecture.Any));
    }

    [Fact]
    public void ArmCpuProfilesAreUnavailableInVirtualBox70()
    {
        var connection = CreateUninitializedConnection("7.0.6");
        Assert.Throws<NotSupportedException>(() => connection.GetCpuProfiles(VirtualBoxCpuArchitecture.ARMv8_64));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    public void ExecutionEngineEnumerationByArchitectureIsUnavailableBeforeVirtualBox71(string version)
    {
        var connection = CreateUninitializedConnection(version);
        Assert.Throws<NotSupportedException>(() => connection.GetExecutionEnginesForVmCpuArchitecture(VirtualBoxCpuArchitecture.AMD64));
    }

    private static VirtualBoxConnection CreateUninitializedConnection(string version)
    {
        var connection = (VirtualBoxConnection)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        typeof(VirtualBoxConnection).GetField("_profile", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(connection, VirtualBoxReleaseProfile.Resolve(version));
        return connection;
    }

    private static void AssertTypedMethod(string name, Type returnType, params Type[] parameterTypes)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(returnType, method!.ReturnType);
        Assert.Equal(parameterTypes, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }

    private static void AssertMethod(string name, params Type[] parameterTypes)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameterTypes, System.Linq.Enumerable.Select(method.GetParameters(), p => p.ParameterType));
    }

}

using System;
using System.Linq;
using System.Security;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineCreationContractTests
{
    [Fact]
    public void CreateOptionsRequireMachineNameAndOperatingSystemType()
    {
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(" ", "Ubuntu_64"));
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions("Test", " "));
    }

    [Fact]
    public void CreateOptionsCopyGroupsAndNormalizeOptionalStrings()
    {
        var groups = new[] { "/Development", "/CI" };
        var options = new VirtualBoxMachineCreateOptions("Build VM", "Ubuntu_64", groups: groups, flags: null);
        groups[0] = "/Changed";
        Assert.Equal("Build VM", options.Name);
        Assert.Equal("Ubuntu_64", options.OSTypeId);
        Assert.Equal(new[] { "/Development", "/CI" }, options.Groups);
        Assert.Equal(string.Empty, options.Flags);
        Assert.Null(options.SettingsFile);
    }

    [Fact]
    public void CreateOptionsDefaultToHostAndMapExplicitArchitecturesToTheGeneratedAbi()
    {
        var options = new VirtualBoxMachineCreateOptions("Test", "Other_64");
        Assert.Equal(VirtualBoxPlatformArchitecture.Host, options.PlatformArchitecture);
        Assert.Equal(0, (int)VirtualBox.Interop.V7_2_24.PlatformArchitecture.None);
        Assert.Equal(1, (int)VirtualBox.Interop.V7_2_24.PlatformArchitecture.x86);
        Assert.Equal(2, (int)VirtualBox.Interop.V7_2_24.PlatformArchitecture.ARM);
    }

    [Fact]
    public void CreateOptionsRejectUnknownPlatformArchitecture()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VirtualBoxMachineCreateOptions("Test", "Other", platformArchitecture: (VirtualBoxPlatformArchitecture)99));
    }

    [Fact]
    public void CreateOptionsAcceptCompleteEncryptionConfigurationWithoutPlaintextPassword()
    {
        using var password = new System.Security.SecureString();
        password.AppendChar('s');
        password.AppendChar('e');
        password.AppendChar('c');
        password.MakeReadOnly();

        var options = new VirtualBoxMachineCreateOptions(
            "Encrypted VM", "Other_64",
            encryptionCipher: "AES-256",
            encryptionPasswordId: "build-key-01",
            encryptionPassword: password);

        Assert.NotNull(options.EncryptionPassword);
        Assert.Equal("AES-256", options.EncryptionCipher);
        Assert.Equal("build-key-01", options.EncryptionPasswordId);
        Assert.Same(password, options.EncryptionPassword);
    }

    [Fact]
    public void CreateOptionsRejectPartialEncryptionConfiguration()
    {
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(
            "Encrypted VM", "Other_64", encryptionCipher: "AES-256"));
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(
            "Encrypted VM", "Other_64", encryptionPasswordId: "key-01"));
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(
            "Encrypted VM", "Other_64", encryptionPassword: new System.Security.SecureString()));
    }

    [Fact]
    public void CreateOptionsRejectDiskImageCipherForVmEncryption()
    {
        using var password = new System.Security.SecureString();
        password.AppendChar('x');
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(
            "Encrypted VM", "Other_64",
            encryptionCipher: "AES-XTS256-PLAIN64",
            encryptionPasswordId: "key-01",
            encryptionPassword: password));
    }

    [Fact]
    public void CreateOptionsRejectEmptyEncryptionPassword()
    {
        using var password = new System.Security.SecureString();
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(
            "Encrypted VM", "Other_64",
            encryptionCipher: "AES-256",
            encryptionPasswordId: "key-01",
            encryptionPassword: password));
    }

    [Fact]
    public void SecurePasswordBstrHandleUsesDedicatedZeroFreeSafeHandle()
    {
        Assert.True(typeof(SecureBStrHandle).IsSubclassOf(typeof(Microsoft.Win32.SafeHandles.SafeHandleZeroOrMinusOneIsInvalid)));
        Assert.NotNull(typeof(SecureBStrHandle).GetMethod(nameof(SecureBStrHandle.Allocate)));
    }

    [Fact]
    public void SecurePasswordBstrHandleMarshalsSecureStringAndRetainsCallerOwnership()
    {
        if (!System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(System.Runtime.InteropServices.OSPlatform.Windows))
            return;

        const string expected = "secure-test-password";
        using var password = new System.Security.SecureString();
        foreach (var character in expected)
            password.AppendChar(character);
        password.MakeReadOnly();

        using (var handle = SecureBStrHandle.Allocate(password))
        {
            Assert.Equal(expected, System.Runtime.InteropServices.Marshal.PtrToStringBSTR(handle.DangerousGetHandle()));
        }

        Assert.Equal(expected.Length, password.Length);
    }

    [Fact]
    public void CreateMachineInteropSignaturesMatchEachReleaseFamily()
    {
        Assert.Equal(6, typeof(VirtualBox.Interop.V6_1_4.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(9, typeof(VirtualBox.Interop.V7_0_6.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(10, typeof(VirtualBox.Interop.V7_1_8.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(10, typeof(VirtualBox.Interop.V7_2_24.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V6_1_4.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V7_0_6.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V7_1_8.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V7_2_24.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
    }


    [Fact]
    public void CleanupModesMatchTheSupportedReleaseInteropEnums()
    {
        Assert.Equal(1, (int)VirtualBoxMachineCleanupMode.UnregisterOnly);
        Assert.Equal(2, (int)VirtualBoxMachineCleanupMode.DetachAllReturnNone);
        Assert.Equal(3, (int)VirtualBoxMachineCleanupMode.DetachAllReturnHardDisksOnly);
        Assert.Equal(4, (int)VirtualBoxMachineCleanupMode.Full);
        Assert.Equal(5, (int)VirtualBoxMachineCleanupMode.DetachAllReturnHardDisksAndVMRemovable);
        Assert.Equal(4, (int)VirtualBox.Interop.V6_1_4.CleanupMode.Full);
        Assert.Equal(5, (int)VirtualBox.Interop.V7_0_6.CleanupMode.DetachAllReturnHardDisksAndVMRemovable);
        Assert.Equal(5, (int)VirtualBox.Interop.V7_1_8.CleanupMode.DetachAllReturnHardDisksAndVMRemovable);
        Assert.Equal(5, (int)VirtualBox.Interop.V7_2_24.CleanupMode.DetachAllReturnHardDisksAndVMRemovable);
    }

    [Fact]
    public void MachineExposesCoreConfigurationSetters()
    {
        var type = typeof(VirtualBoxMachine);
        foreach (var methodName in new[] { "SetName", "SetDescription", "SetOSTypeId", "SetGroups", "SetCPUCount", "SetMemorySize" })
        {
            var method = type.GetMethod(methodName);
            Assert.NotNull(method);
            Assert.Equal(typeof(void), method!.ReturnType);
        }
    }

    [Fact]
    public void MachineExposesManagedUnregisterAndDeleteConfigProgress()
    {
        var method = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.UnregisterAndDeleteConfig));
        Assert.NotNull(method);
        Assert.Equal(typeof(VirtualBoxProgress), method!.ReturnType);
        var parameter = Assert.Single(method.GetParameters());
        Assert.Equal(typeof(VirtualBoxMachineCleanupMode), parameter.ParameterType);
        Assert.Equal(VirtualBoxMachineCleanupMode.UnregisterOnly, parameter.DefaultValue);
    }

    [Fact]
    public void OpenMachineInteropSignaturesMatchEachReleaseFamily()
    {
        Assert.Equal(2, typeof(VirtualBox.Interop.V6_1_4.IVirtualBox).GetMethod("OpenMachine")!.GetParameters().Length);
        Assert.Equal(3, typeof(VirtualBox.Interop.V7_0_6.IVirtualBox).GetMethod("OpenMachine")!.GetParameters().Length);
        Assert.Equal(3, typeof(VirtualBox.Interop.V7_1_8.IVirtualBox).GetMethod("OpenMachine")!.GetParameters().Length);
        Assert.Equal(3, typeof(VirtualBox.Interop.V7_2_24.IVirtualBox).GetMethod("OpenMachine")!.GetParameters().Length);
    }

    [Fact]
    public void ConnectionExposesPasswordAwareOpenMachine()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.OpenMachine));
        Assert.NotNull(method);
        Assert.Equal(typeof(VirtualBoxMachine), method!.ReturnType);
        Assert.Equal(typeof(string), method.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(SecureString), method.GetParameters()[1].ParameterType);
        Assert.Null(method.GetParameters()[1].DefaultValue);
    }

    [Fact]
    public void ConnectionExposesDistinctCreateAndRegisterOperations()
    {
        var methods = typeof(VirtualBoxConnection).GetMethods().Select(method => method.Name).ToArray();
        Assert.Contains("CreateMachine", methods);
        Assert.Contains("RegisterMachine", methods);
        Assert.Equal(typeof(VirtualBoxMachine), typeof(VirtualBoxConnection).GetMethod("CreateMachine")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxConnection).GetMethod("RegisterMachine")!.ReturnType);
    }
}

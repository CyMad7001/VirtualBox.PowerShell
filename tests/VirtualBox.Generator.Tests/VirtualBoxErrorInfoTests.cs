using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxErrorInfoTests
{
    [Fact]
    public void ErrorInfoAbiIsStableAcrossAllSupportedReleaseContracts()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IVirtualBoxErrorInfo));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IVirtualBoxErrorInfo));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IVirtualBoxErrorInfo));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IVirtualBoxErrorInfo));
    }

    [Fact]
    public void ErrorInfoSnapshotPreservesTheExtendedErrorChain()
    {
        var previous = new VirtualBoxErrorInfo(unchecked((int)0x80004005), 11,
            "{11111111-2222-3333-4444-555555555555}", "VBoxGuest", "inner failure", null);
        var current = new VirtualBoxErrorInfo(unchecked((int)0x80004005), 22,
            "{aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee}", "VBoxSVC", "outer failure", previous);

        Assert.Equal(unchecked((int)0x80004005), current.ResultCode);
        Assert.Equal(22, current.ResultDetail);
        Assert.Equal("{aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee}", current.InterfaceId);
        Assert.Equal("VBoxSVC", current.Component);
        Assert.Equal("outer failure", current.Text);
        Assert.Same(previous, current.Next);
        Assert.Equal("inner failure", current.Next!.Text);
        Assert.Null(current.Next.Next);
    }

    private static void AssertRelease(Type errorInfo)
    {
        Assert.Equal(new Guid("c1bcc6d5-7966-481d-ab0b-d0ed73e28135"), errorInfo.GUID);
        AssertMethod(errorInfo, "ResultCode", typeof(int).MakeByRefType());
        AssertMethod(errorInfo, "ResultDetail", typeof(int).MakeByRefType());
        AssertMethod(errorInfo, "InterfaceID", typeof(IntPtr).MakeByRefType());
        AssertMethod(errorInfo, "Component", typeof(IntPtr).MakeByRefType());
        AssertMethod(errorInfo, "Text", typeof(IntPtr).MakeByRefType());
        AssertMethod(errorInfo, "Next", typeof(IntPtr).MakeByRefType());
    }

    private static void AssertMethod(Type type, string name, Type parameterType)
    {
        var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance);
        Assert.NotNull(method);
        Assert.Equal(parameterType, method!.GetParameters()[0].ParameterType);
    }
}

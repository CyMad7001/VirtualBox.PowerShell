using System;
using System.Runtime.CompilerServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineVideoMemoryTests
{
    [Fact]
    public void MachineExposesVramSizeGetterAndSetter()
    {
        var property = typeof(VirtualBoxMachine).GetProperty(nameof(VirtualBoxMachine.VRAMSize));
        Assert.NotNull(property);
        Assert.Equal(typeof(uint), property!.PropertyType);
        Assert.True(property.CanRead);

        var method = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetVRAMSize));
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(new[] { typeof(uint) }, Array.ConvertAll(method.GetParameters(), parameter => parameter.ParameterType));
    }

    [Fact]
    public void RejectsZeroVramSizeBeforeAccessingComObject()
    {
        var machine = (VirtualBoxMachine)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));

        Assert.Throws<ArgumentOutOfRangeException>(() => machine.SetVRAMSize(0));
    }
}

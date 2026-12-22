using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxComEnumCompatibilityTests
{
    [Fact]
    public void MachineStateNamesMapAcrossReleaseFamiliesWithoutReusingNumericValues()
    {
        Assert.Equal(5, Convert.ToInt32(Enum.Parse(typeof(VirtualBox.Interop.V6_1_4.MachineState), "Running")));
        Assert.Equal(6, Convert.ToInt32(Enum.Parse(typeof(VirtualBox.Interop.V7_2_24.MachineState), "Running")));

        AssertMapsAllNames(typeof(VirtualBox.Interop.V6_1_4.MachineState));
        AssertMapsAllNames(typeof(VirtualBox.Interop.V7_0_6.MachineState));
        AssertMapsAllNames(typeof(VirtualBox.Interop.V7_1_8.MachineState));
        AssertMapsAllNames(typeof(VirtualBox.Interop.V7_2_24.MachineState));
    }

    [Fact]
    public void LockTypeNumericValuesRemainCompatibleAcrossReleaseFamilies()
    {
        AssertEnumValuesEqual(
            typeof(VirtualBox.Interop.V6_1_4.LockType),
            typeof(VirtualBox.Interop.V7_2_24.LockType));
        AssertEnumValuesEqual(
            typeof(VirtualBox.Interop.V7_0_6.LockType),
            typeof(VirtualBox.Interop.V7_2_24.LockType));
        AssertEnumValuesEqual(
            typeof(VirtualBox.Interop.V7_1_8.LockType),
            typeof(VirtualBox.Interop.V7_2_24.LockType));
    }

    private static void AssertMapsAllNames(Type releaseEnum)
    {
        foreach (var name in Enum.GetNames(releaseEnum))
        {
            Assert.True(
                Enum.TryParse(name, ignoreCase: false, out VirtualBox.Interop.V7_2_24.MachineState expected),
                $"The runtime state contract is missing '{name}' from {releaseEnum.FullName}.");

            Assert.Equal(expected, MachineStateCompatibilityMapper.FromReleaseName(name));
        }
    }

    private static void AssertEnumValuesEqual(Type releaseEnum, Type baselineEnum)
    {
        Assert.Equal(Enum.GetNames(baselineEnum), Enum.GetNames(releaseEnum));
        foreach (var name in Enum.GetNames(releaseEnum))
        {
            var actual = Convert.ToInt32(Enum.Parse(releaseEnum, name));
            var expected = Convert.ToInt32(Enum.Parse(baselineEnum, name));
            Assert.Equal(expected, actual);
        }
    }
}

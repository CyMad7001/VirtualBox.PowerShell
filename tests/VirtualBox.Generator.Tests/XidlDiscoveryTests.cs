using VirtualBox.Generator.Discovery;

namespace VirtualBox.Generator.Tests;

public sealed class XidlDiscoveryTests
{
    [Fact]
    public void DiscoversInterfaceMethodsPropertiesEnumsAndStructs()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <interface name="IMachine" uuid="11111111-1111-1111-1111-111111111111" extends="IUnknown">
                    <attribute name="Name" type="wstring" getter="getName" setter="setName" />
                    <method name="LockMachine" return="HRESULT"><param name="session" type="ISession" dir="in" /></method>
                  </interface>
                  <enum name="MachineState"><const name="PoweredOff" value="1" /></enum>
                  <struct name="Point"><field name="X" type="long" /></struct>
                  <const name="ApiVersion" type="wstring" value="7.2" />
                </idl>
                """);
            var result = XidlDiscovery.Discover(path, "test");
            Assert.Single(result.Interfaces);
            Assert.Equal("IMachine", result.Interfaces[0].Name);
            Assert.Single(result.Interfaces[0].Attributes);
            Assert.Single(result.Interfaces[0].Methods);
            Assert.Single(result.Enums);
            Assert.Single(result.Structs);
            Assert.Single(result.Constants);
            Assert.Equal(64, result.SourceSha256.Length);
        }
        finally { File.Delete(path); }
    }
}

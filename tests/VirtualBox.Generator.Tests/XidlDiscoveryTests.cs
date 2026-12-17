using Xunit;
using VirtualBox.Generator.Discovery;

namespace VirtualBox.Generator.Tests;

public sealed class XidlDiscoveryTests
{
    [Fact]
    public void DiscoversDeclarationsAndRetainsUnrecognizedXidlMetadata()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl xmlns="urn:virtualbox:test" version="7.2">
                  <library name="VBox">
                    <interface name="IMachine" uuid="11111111-1111-1111-1111-111111111111" extends="IUnknown" internal="false">
                      <attribute name="Name" type="wstring" getter="getName" setter="setName" mod="string" />
                      <method name="LockMachine" return="HRESULT" wrap="1"><param name="session" type="ISession" dir="in" nullable="notnull" /></method>
                      <method name="getProgress"><param name="progress" type="IProgress" dir="return" /></method>
                      <method name="listNames"><param name="names" type="wstring" dir="out" safearray="yes" /></method>
                    </interface>
                    <enum name="MachineState" uuid="22222222-2222-2222-2222-222222222222"><const name="PoweredOff" value="1" /></enum>
                    <struct name="Point" uuid="33333333-3333-3333-3333-333333333333"><field name="X" type="long" /></struct>
                    <const name="ApiVersion" type="wstring" value="7.2" />
                    <futureConstruct custom="preserve"><nested value="yes" /></futureConstruct>
                  </library>
                </idl>
                """);

            var result = XidlDiscovery.Discover(path, "7.2-test");
            Assert.Single(result.Interfaces);
            Assert.Equal("IMachine", result.Interfaces[0].Name);
            Assert.Equal("false", result.Interfaces[0].Metadata!["internal"]);
            Assert.Single(result.Interfaces[0].Attributes);
            Assert.Equal(3, result.Interfaces[0].Methods.Count);
            Assert.Equal("1", result.Interfaces[0].Methods[0].Metadata!["wrap"]);
            Assert.Equal("notnull", result.Interfaces[0].Methods[0].Parameters[0].Nullable);
            Assert.Equal("IProgress", result.Interfaces[0].Methods[1].ReturnType);
            Assert.Equal("return", result.Interfaces[0].Methods[1].Parameters[0].Direction);
            Assert.Equal("yes", result.Interfaces[0].Methods[2].Parameters[0].Metadata!["safearray"]);
            Assert.Equal("out", result.Interfaces[0].Methods[2].Parameters[0].Direction);
            Assert.Single(result.Enums);
            Assert.Equal("22222222-2222-2222-2222-222222222222", result.Enums[0].Metadata!["uuid"]);
            Assert.Single(result.Structs);
            Assert.Equal("33333333-3333-3333-3333-333333333333", result.Structs[0].Metadata!["uuid"]);
            Assert.Single(result.Constants);
            Assert.Equal("futureConstruct", result.Source.Children[0].Children[^1].Name);
            Assert.Equal("yes", result.Source.Children[0].Children[^1].Children[0].Attributes["value"]);
            Assert.Equal(64, result.SourceSha256.Length);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<FileNotFoundException>(() => XidlDiscovery.Discover(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xidl"), "test"));
    }
}

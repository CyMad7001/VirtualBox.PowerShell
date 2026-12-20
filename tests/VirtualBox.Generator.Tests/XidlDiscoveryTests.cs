using System.Text.Json;
using Xunit;
using VirtualBox.Generator.Discovery;
using VirtualBox.Generator.Generation;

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
                    <interface name="IVirtualBox" uuid="2ce10519-3c09-45d8-a12d-e887786146b7" extends="$unknown" wsmap="managed" reservedMethods="6">
                      <attribute name="machines" type="IMachine" getter="getMachines" setter="setMachines" readonly="yes" safearray="yes" />
                      <method name="LockMachine" wrap="1"><param name="session" type="ISession" dir="in" nullable="notnull"><desc>Session object to lock.</desc></param></method>
                      <attribute name="machineGroups" type="wstring" readonly="yes" safearray="yes" />
                      <method name="getProgress"><param name="progress" type="IProgress" dir="return" /></method>
                      <method name="listNames"><param name="names" type="wstring" dir="out" safearray="yes" /></method>
                    </interface>
                    <enum name="MachineState" uuid="00bc01b5-00a4-48db-000a-9061008357aa"><desc>Machine state choices.</desc><const name="PoweredOff" value="1"><desc>Machine is powered off.</desc></const></enum>
                    <struct name="Point" uuid="33333333-3333-3333-3333-333333333333"><desc>Two-dimensional point.</desc><field name="X" type="long"><desc>Horizontal coordinate.</desc></field></struct>
                    <const name="ApiVersion" type="wstring" value="7.2"><desc>API version constant.</desc></const>
                    <typedef name="MachineId" type="wstring" wsmap="managed"><desc>Machine identifier.</desc></typedef>
                    <futureConstruct custom="preserve"><nested value="yes" /></futureConstruct>
                  </library>
                </idl>
                """);

            var result = XidlDiscovery.Discover(path, "7.2-test");
            var api = Assert.Single(result.Interfaces);
            Assert.Equal("IVirtualBox", api.Name);
            Assert.Equal("2ce10519-3c09-45d8-a12d-e887786146b7", api.Uuid);
            Assert.Equal("$unknown", api.Extends);
            Assert.Equal("managed", api.Metadata!["wsmap"]);
            Assert.Equal("6", api.Metadata["reservedMethods"]);
            Assert.Equal(2, api.Attributes.Count);
            Assert.Equal("yes", api.Attributes[0].Metadata!["readonly"]);
            Assert.Equal("yes", api.Attributes[0].Metadata["safearray"]);
            Assert.Equal("IMachine", api.Attributes[0].Type);
            Assert.Equal("getMachines", api.Attributes[0].Getter);
            Assert.Equal("setMachines", api.Attributes[0].Setter);
            Assert.Equal(new[] { "attribute:0:machines", "method:0:LockMachine", "attribute:1:machineGroups", "method:1:getProgress", "method:2:listNames" },
                api.MemberOrder.Select(x => x.Kind + ":" + x.Index + ":" + x.Name));
            Assert.Equal(3, api.Methods.Count);
            Assert.Equal("1", api.Methods[0].Metadata!["wrap"]);
            Assert.Equal("notnull", api.Methods[0].Parameters[0].Nullable);
            Assert.Equal("Session object to lock.", api.Methods[0].Parameters[0].Description);
            Assert.Equal("IProgress", api.Methods[1].ReturnType);
            Assert.Equal("return", api.Methods[1].Parameters[0].Direction);
            Assert.Equal("yes", api.Methods[2].Parameters[0].Metadata!["safearray"]);
            Assert.Equal("out", api.Methods[2].Parameters[0].Direction);
            Assert.Single(result.Enums);
            Assert.Equal("Machine state choices.", result.Enums[0].Description);
            Assert.Equal("Machine is powered off.", result.Enums[0].Values[0].Description);
            Assert.Equal("00bc01b5-00a4-48db-000a-9061008357aa", result.Enums[0].Metadata!["uuid"]);
            Assert.Single(result.Structs);
            Assert.Equal("Two-dimensional point.", result.Structs[0].Description);
            Assert.Equal("Horizontal coordinate.", result.Structs[0].Fields[0].Description);
            Assert.Equal("33333333-3333-3333-3333-333333333333", result.Structs[0].Metadata!["uuid"]);
            Assert.Single(result.Constants);
            Assert.Equal("API version constant.", result.Constants[0].Description);
            var typedef = Assert.Single(result.Typedefs);
            Assert.Equal("MachineId", typedef.Name);
            Assert.Equal("wstring", typedef.Type);
            Assert.Equal("managed", typedef.Metadata!["wsmap"]);
            Assert.Equal("Machine identifier.", typedef.Description);
            var generatedCatalog = CSharpCatalogGenerator.Generate(result);
            Assert.Contains("getMachines", generatedCatalog);
            Assert.Contains("setMachines", generatedCatalog);
            Assert.Contains("Machine state choices.", generatedCatalog);
            Assert.Contains("Machine is powered off.", generatedCatalog);
            Assert.Contains("Two-dimensional point.", generatedCatalog);
            Assert.Contains("Horizontal coordinate.", generatedCatalog);
            Assert.Contains("API version constant.", generatedCatalog);
            Assert.Contains("Machine identifier.", generatedCatalog);
            Assert.Contains("Session object to lock.", generatedCatalog);
            var machinesPosition = generatedCatalog.IndexOf("machines", StringComparison.Ordinal);
            var lockMachinePosition = generatedCatalog.IndexOf("LockMachine", StringComparison.Ordinal);
            var machineGroupsPosition = generatedCatalog.IndexOf("machineGroups", StringComparison.Ordinal);
            Assert.True(machinesPosition < lockMachinePosition && lockMachinePosition < machineGroupsPosition,
                "Generated interface members must retain their XIDL declaration order.");
            Assert.Contains("new(\"MachineId\", \"wstring\", new ApiMetadataEntry[] { new ApiMetadataEntry(\"wsmap\", \"managed\") }, \"Machine identifier.\")", generatedCatalog);
            var persistedManifest = JsonSerializer.Serialize(result);
            var restoredManifest = JsonSerializer.Deserialize<ApiManifest>(persistedManifest);
            Assert.NotNull(restoredManifest);
            Assert.Equal("1.4", restoredManifest.SchemaVersion);
            var restoredTypedef = Assert.Single(restoredManifest.Typedefs);
            Assert.Equal("MachineId", restoredTypedef.Name);
            Assert.Equal("managed", restoredTypedef.Metadata!["wsmap"]);
            Assert.Equal(api.MemberOrder, restoredManifest.Interfaces.Single().MemberOrder);
            Assert.Equal("Machine state choices.", restoredManifest.Enums.Single().Description);
            Assert.Equal("Horizontal coordinate.", restoredManifest.Structs.Single().Fields.Single().Description);
            Assert.Equal("API version constant.", restoredManifest.Constants.Single().Description);
            Assert.Equal("Machine identifier.", restoredManifest.Typedefs.Single().Description);
            Assert.Equal("Session object to lock.", restoredManifest.Interfaces.Single().Methods[0].Parameters[0].Description);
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

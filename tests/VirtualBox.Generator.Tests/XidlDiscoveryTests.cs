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
                <idl xmlns="urn:virtualbox:test" xmlns:ext="urn:virtualbox:extension" version="7.2">
                  <library name="VirtualBox">
                    <interface name="IVirtualBox" uuid="2ce10519-3c09-45d8-a12d-e887786146b7" extends="$unknown" wsmap="managed" reservedMethods="6" doc="  Main   API interface  ">
                      <attribute name="machines" type="IMachine" getter="getMachines" setter="setMachines" readonly="yes" ext:readonly="extension-value" safearray="yes" />
                      <method name="LockMachine" wrap="1" doc="  Lock   a machine  "><desc>This nested description loses to the non-empty doc attribute.</desc><param name="session" type="ISession" dir="in" nullable="notnull" doc="   "><desc>Session   object to <em>lock</em>.</desc></param></method>
                      <method name="documented"><desc>  First   paragraph <em>with inline markup</em>
                         and a second line. </desc></method>
                      <attribute name="machineGroups" type="wstring" readonly="yes" safearray="yes" />
                      <method name="getProgress"><param name="progress" type="IProgress" dir="return" /></method>
                      <method name="listNames"><param name="names" type="wstring" dir="out" safearray="yes" /></method>
                    </interface>
                    <enum name="MachineState" uuid="00bc01b5-00a4-48db-000a-9061008357aa"><desc>Machine state choices.</desc><const name="PoweredOff" value="1"><desc>Machine is powered off.</desc></const></enum>
                    <struct name="Point" uuid="33333333-3333-3333-3333-333333333333"><desc>Two-dimensional point.</desc><field name="X" type="long"><desc>Horizontal coordinate.</desc></field></struct>
                    <const name="ApiVersion" type="wstring" value="7.2"><desc>API version constant.</desc></const>
                    <typedef name="MachineId" type="wstring" wsmap="managed"><desc>Machine identifier.</desc></typedef>
                    <ext:interface name="ExtensionOnly" extends="$unknown" />
                    <ext:class />
                    <futureConstruct custom="preserve" ext:marker="qualified" xmlns:local="urn:virtualbox:local"><nested value="yes" ext:value="qualified" local:code="L1" /><ext:futureElement ext:marker="prefixed" /></futureConstruct>
                  </library>
                </idl>
                """);

            var result = XidlDiscovery.Discover(path, "7.2-test");
            var api = Assert.Single(result.Interfaces);
            Assert.Equal("IVirtualBox", api.Name);
            Assert.Equal("Main API interface", api.Description);
            Assert.Equal("2ce10519-3c09-45d8-a12d-e887786146b7", api.Uuid);
            Assert.Equal("$unknown", api.Extends);
            Assert.Equal("managed", api.Metadata!["wsmap"]);
            Assert.Equal("6", api.Metadata!["reservedMethods"]);
            Assert.Equal(2, api.Attributes.Count);
            Assert.Equal("yes", api.Attributes[0].Metadata!["readonly"]);
            Assert.Equal("extension-value", api.Attributes[0].Metadata!["{urn:virtualbox:extension}readonly"]);
            Assert.Equal("yes", api.Attributes[0].Metadata!["safearray"]);
            Assert.Equal("IMachine", api.Attributes[0].Type);
            Assert.Equal("getMachines", api.Attributes[0].Getter);
            Assert.Equal("setMachines", api.Attributes[0].Setter);
            Assert.Equal(new[] { "attribute:0:machines", "method:0:LockMachine", "method:1:documented", "attribute:1:machineGroups", "method:2:getProgress", "method:3:listNames" },
                api.MemberOrder.Select(x => x.Kind + ":" + x.Index + ":" + x.Name));
            Assert.Equal(4, api.Methods.Count);
            Assert.Equal("1", api.Methods[0].Metadata!["wrap"]);
            Assert.Equal("notnull", api.Methods[0].Parameters[0].Nullable);
            Assert.Equal("Lock a machine", api.Methods[0].Description);
            Assert.Equal("Session object to lock.", api.Methods[0].Parameters[0].Description);
            Assert.Equal("First paragraph with inline markup and a second line.", api.Methods[1].Description);
            Assert.DoesNotContain(result.Interfaces, item => item.Name == "ExtensionOnly");
            Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code == "XIDL002");
            Assert.Equal("IProgress", api.Methods[2].ReturnType);
            Assert.Equal("return", api.Methods[2].Parameters[0].Direction);
            Assert.Equal("yes", api.Methods[3].Parameters[0].Metadata!["safearray"]);
            Assert.Equal("out", api.Methods[3].Parameters[0].Direction);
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
            Assert.NotNull(result.Library);
            Assert.Equal("VirtualBox", result.Library.Name);
            Assert.Empty(result.Coclasses);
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
            Assert.Equal("1.6", restoredManifest.SchemaVersion);
            Assert.Equal(result.Library?.Name, restoredManifest.Library?.Name);
            Assert.Equal(result.Library?.Uuid, restoredManifest.Library?.Uuid);
            Assert.Equal(result.Library?.Version, restoredManifest.Library?.Version);
            Assert.Equal(result.Coclasses.Select(item => item.Name), restoredManifest.Coclasses.Select(item => item.Name));
            Assert.Equal(result.Coclasses.SelectMany(item => item.Interfaces).Select(item => item.Name),
                restoredManifest.Coclasses.SelectMany(item => item.Interfaces).Select(item => item.Name));
            var restoredTypedef = Assert.Single(restoredManifest.Typedefs);
            Assert.Equal("MachineId", restoredTypedef.Name);
            Assert.Equal("managed", restoredTypedef.Metadata!["wsmap"]);
            Assert.Equal(api.MemberOrder, restoredManifest.Interfaces.Single().MemberOrder);
            Assert.Equal("Machine state choices.", restoredManifest.Enums.Single().Description);
            Assert.Equal("Horizontal coordinate.", restoredManifest.Structs.Single().Fields.Single().Description);
            Assert.Equal("API version constant.", restoredManifest.Constants.Single().Description);
            Assert.Equal("Machine identifier.", restoredManifest.Typedefs.Single().Description);
            Assert.Equal("Session object to lock.", restoredManifest.Interfaces.Single().Methods[0].Parameters[0].Description);
            Assert.Equal("First paragraph with inline markup and a second line.", restoredManifest.Interfaces.Single().Methods[1].Description);
            Assert.Equal("futureConstruct", result.Source.Children[0].Children[^1].Name);
            Assert.Equal("yes", result.Source.Children[0].Children[^1].Children[0].Attributes["value"]);
            Assert.Equal("urn:virtualbox:test", result.Source.NamespaceUri);
            Assert.Null(result.Source.Prefix);
            Assert.Equal("urn:virtualbox:test", result.Source.NamespaceDeclarations[string.Empty]);
            Assert.Equal("urn:virtualbox:extension", result.Source.NamespaceDeclarations["ext"]);
            Assert.Equal("urn:virtualbox:test", result.Source.Children[0].NamespaceUri);
            var futureNode = result.Source.Children[0].Children[^1];
            Assert.Equal("qualified", futureNode.Attributes["{urn:virtualbox:extension}marker"]);
            Assert.Equal("urn:virtualbox:local", futureNode.NamespaceDeclarations["local"]);
            Assert.Equal("yes", futureNode.Children[0].Attributes["value"]);
            Assert.Equal("qualified", futureNode.Children[0].Attributes["{urn:virtualbox:extension}value"]);
            Assert.Equal("L1", futureNode.Children[0].Attributes["{urn:virtualbox:local}code"]);
            Assert.Equal("urn:virtualbox:extension", futureNode.Children[1].NamespaceUri);
            Assert.Equal("ext", futureNode.Children[1].Prefix);
            Assert.Equal("prefixed", futureNode.Children[1].Attributes["{urn:virtualbox:extension}marker"]);
            Assert.Equal("urn:virtualbox:test", restoredManifest.Source.NamespaceUri);
            Assert.Equal("urn:virtualbox:extension", restoredManifest.Source.NamespaceDeclarations["ext"]);
            var restoredFutureNode = restoredManifest.Source.Children[0].Children[^1];
            Assert.Equal("urn:virtualbox:local", restoredFutureNode.NamespaceDeclarations["local"]);
            Assert.Equal("qualified", restoredFutureNode.Children[0].Attributes["{urn:virtualbox:extension}value"]);
            Assert.Equal("L1", restoredFutureNode.Children[0].Attributes["{urn:virtualbox:local}code"]);
            Assert.Equal("ext", restoredFutureNode.Children[1].Prefix);
            Assert.Equal("urn:virtualbox:extension", restoredFutureNode.Children[1].NamespaceUri);
            Assert.Equal(64, result.SourceSha256.Length);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void DiscoversRepresentativeVirtualBox72XidlPatternsWithoutResolvingExternalDtd()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <?xml version="1.0" encoding="utf-8"?>
                <!DOCTYPE idl SYSTEM "VirtualBox.dtd">
                <idl>
                  <enum name="GraphicsControllerType" uuid="e1379bad-ae01-493d-abf5-740a95c41676">
                    <desc>Graphics controller type.</desc>
                    <const name="Null" value="0" />
                    <const name="VBoxVGA" value="1" />
                  </enum>
                  <interface name="IDnDBase" extends="$unknown" uuid="00727A73-000A-4C4A-006D-E7D300351186"
                             wsmap="managed" reservedMethods="1" reservedAttributes="2">
                    <desc>Base abstract interface for drag and drop.</desc>
                    <attribute name="formats" type="wstring" safearray="yes" readonly="yes">
                      <desc>Supported drag and drop formats.</desc>
                    </attribute>
                    <method name="isFormatSupported">
                      <param name="format" type="wstring" dir="in" />
                    </method>
                  </interface>
                  <interface name="IDnDSource" extends="IDnDBase" uuid="d23a9ca3-42da-c94b-8aec-21968e08355d"
                             wsmap="managed" reservedMethods="1" reservedAttributes="2">
                    <desc>Abstract interface for handling drag and drop sources.</desc>
                    <method name="dragIsPending">
                      <param name="screenId" type="unsigned long" dir="in" />
                      <param name="formats" type="wstring" dir="out" safearray="yes" />
                      <param name="allowedActions" type="DnDAction" dir="out" safearray="yes" />
                    </method>
                  </interface>
                  <interface name="IGuestDirectory" extends="IDirectory" uuid="cc830458-4974-a19c-4dc6-cc98c2269626" wsmap="managed">
                    <attribute name="midlDoesNotLikeEmptyInterfaces" readonly="yes" type="boolean" />
                  </interface>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2.24");

            Assert.Equal("7.2.24", manifest.VirtualBoxVersion);
            Assert.Equal(3, manifest.Interfaces.Count);
            var baseInterface = manifest.Interfaces.Single(x => x.Name == "IDnDBase");
            Assert.Equal("00727A73-000A-4C4A-006D-E7D300351186", baseInterface.Uuid);
            Assert.Equal("$unknown", baseInterface.Extends);
            Assert.Equal("1", baseInterface.Metadata!["reservedMethods"]);
            Assert.Equal("2", baseInterface.Metadata["reservedAttributes"]);
            Assert.Equal("yes", Assert.Single(baseInterface.Attributes).Metadata!["safearray"]);
            Assert.Equal("Supported drag and drop formats.", baseInterface.Attributes[0].Description);

            var sourceInterface = manifest.Interfaces.Single(x => x.Name == "IDnDSource");
            Assert.Equal("IDnDBase", sourceInterface.Extends);
            var dragMethod = Assert.Single(sourceInterface.Methods);
            Assert.Equal("dragIsPending", dragMethod.Name);
            Assert.Equal(new[] { "in", "out", "out" }, dragMethod.Parameters.Select(x => x.Direction));
            Assert.Equal("yes", dragMethod.Parameters[1].Metadata!["safearray"]);
            Assert.Equal("yes", dragMethod.Parameters[2].Metadata!["safearray"]);

            var placeholderInterface = manifest.Interfaces.Single(x => x.Name == "IGuestDirectory");
            Assert.Equal("IDirectory", placeholderInterface.Extends);
            Assert.Equal("boolean", Assert.Single(placeholderInterface.Attributes).Type);
            Assert.Equal(new[] { "Null", "VBoxVGA" }, manifest.Enums.Single().Values.Select(x => x.Name));
            Assert.Empty(manifest.Diagnostics);

            var catalog = CSharpCatalogGenerator.Generate(manifest);
            Assert.Contains("IDnDSource", catalog);
            Assert.Contains("dragIsPending", catalog);
            Assert.Contains("allowedActions", catalog);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PreservesRepeatedMethodNamesAndSkipsUnknownNodesInMemberOrderProjection()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <interface name="IRepeatedMembers" extends="$unknown">
                    <method name="Repeat">
                      <param name="firstArgument" type="wstring" dir="in" />
                    </method>
                    <extension marker="retained-in-source-tree" />
                    <attribute name="Middle" type="long" readonly="yes" />
                    <method name="Repeat">
                      <param name="secondArgument" type="long" dir="out" />
                    </method>
                    <method name="After" />
                  </interface>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2.24");
            var api = Assert.Single(manifest.Interfaces);

            Assert.Equal(
                new[] { "method:0:Repeat", "attribute:0:Middle", "method:1:Repeat", "method:2:After" },
                api.MemberOrder.Select(member => $"{member.Kind}:{member.Index}:{member.Name}"));
            Assert.Equal(3, api.Methods.Count);
            Assert.Equal("firstArgument", api.Methods[0].Parameters[0].Name);
            Assert.Equal("secondArgument", api.Methods[1].Parameters[0].Name);
            Assert.Equal("extension", manifest.Source.Children.Single().Children[1].Name);
            Assert.Equal("retained-in-source-tree", manifest.Source.Children.Single().Children[1].Attributes["marker"]);

            var catalog = CSharpCatalogGenerator.Generate(manifest);
            var firstParameter = catalog.IndexOf("firstArgument", StringComparison.Ordinal);
            var middleAttribute = catalog.IndexOf("Middle", StringComparison.Ordinal);
            var secondParameter = catalog.IndexOf("secondArgument", StringComparison.Ordinal);
            var trailingMethod = catalog.IndexOf("After", StringComparison.Ordinal);

            Assert.True(firstParameter >= 0 && firstParameter < middleAttribute,
                "The first repeated method must remain before the intervening attribute.");
            Assert.True(middleAttribute < secondParameter && secondParameter < trailingMethod,
                "The second repeated method and trailing method must retain their source positions.");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ProjectsTypeLibraryAndCoclassActivationMetadata()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <library name="VirtualBox" uuid="d7569351-1750-46f0-936e-bd127d5bc264" version="1.3">
                    <application name="VirtualBox" uuid="819B4D85-9CEE-493C-B6FC-64FFE759B3C9">
                      <module name="VBoxSVC" context="LocalServer">
                        <class name="VirtualBox" uuid="B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F" namespace="virtualbox.org">
                          <interface name="IVirtualBox" default="yes" />
                        </class>
                      </module>
                    </application>
                  </library>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2.4");
            Assert.Equal("1.6", manifest.SchemaVersion);
            Assert.NotNull(manifest.Library);
            Assert.Equal("VirtualBox", manifest.Library.Name);
            Assert.Equal("d7569351-1750-46f0-936e-bd127d5bc264", manifest.Library.Uuid);
            Assert.Equal("1.3", manifest.Library.Version);
            Assert.Empty(manifest.Interfaces);

            var coclass = Assert.Single(manifest.Coclasses);
            Assert.Equal("VirtualBox", coclass.Name);
            Assert.Equal("B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F", coclass.Uuid);
            Assert.Equal("virtualbox.org", coclass.Namespace);
            Assert.Equal("VirtualBox", coclass.ApplicationName);
            Assert.Equal("819B4D85-9CEE-493C-B6FC-64FFE759B3C9", coclass.ApplicationUuid);
            Assert.Equal("VBoxSVC", coclass.ModuleName);
            Assert.Equal("LocalServer", coclass.ModuleContext);
            var defaultInterface = Assert.Single(coclass.Interfaces);
            Assert.Equal("IVirtualBox", defaultInterface.Name);
            Assert.True(defaultInterface.IsDefault);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void DoesNotPromoteCoclassDefaultInterfaceReferencesIntoDeclarations()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <library>
                    <application name="VirtualBox">
                      <interface name="IReal" uuid="d0a0163f-e254-4e5b-a1f2-011cf991c38d" extends="$unknown" />
                      <class name="VirtualBox" uuid="B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F">
                        <interface name="IReal" default="yes" />
                      </class>
                    </application>
                  </library>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2-test");
            var api = Assert.Single(manifest.Interfaces);
            Assert.Equal("IReal", api.Name);
            var typeIndex = ApiTypeIndex.Build(manifest);
            Assert.DoesNotContain(typeIndex.Diagnostics, diagnostic => diagnostic.Code == "XIDL101");

            var application = Assert.Single(Assert.Single(manifest.Source.Children).Children);
            var classNode = Assert.Single(application.Children, node => node.Name == "class");
            Assert.Equal("interface", Assert.Single(classNode.Children).Name);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PreservesMembersInsideConditionalXidlWrappersAndTheirTargets()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <library>
                    <interface name="IConditional" extends="$unknown">
                      <attribute name="Before" type="wstring" readonly="yes" />
                      <if target="midl"><method name="Variant"><param name="value" type="wstring" dir="in" /></method></if>
                      <method name="After" />
                      <if target="xpidl"><method name="Variant"><param name="value" type="IToken" dir="in" /></method></if>
                    </interface>
                  </library>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2-test");
            var api = Assert.Single(manifest.Interfaces);

            Assert.Equal(new[] { "attribute:0:Before", "method:0:Variant", "method:1:After", "method:2:Variant" },
                api.MemberOrder.Select(x => x.Kind + ":" + x.Index + ":" + x.Name));
            Assert.Equal("midl", api.Methods[0].Metadata!["xidlConditionalTarget"]);
            Assert.Equal("xpidl", api.Methods[2].Metadata!["xidlConditionalTarget"]);
            Assert.Equal("wstring", api.Methods[0].Parameters[0].Type);
            Assert.Equal("IToken", api.Methods[2].Parameters[0].Type);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void PreservesInheritedConditionalTargetsForTopLevelInterfaces()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <library name="VirtualBox">
                    <if target="wsdl">
                      <interface name="IWebsessionManager" uuid="930c8fea-453a-4a65-aca9-19ed9a872f88" extends="$unknown" />
                    </if>
                    <interface name="IVirtualBox" uuid="2ce10519-3c09-45d8-a12d-e887786146b7" extends="$unknown" />
                  </library>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2.24");
            var webServiceInterface = Assert.Single(manifest.Interfaces, item => item.Name == "IWebsessionManager");
            var comInterface = Assert.Single(manifest.Interfaces, item => item.Name == "IVirtualBox");

            Assert.Equal("wsdl", webServiceInterface.Metadata!["xidlConditionalTarget"]);
            Assert.Equal(ComXidlTargetApplicability.Excluded, ComXidlTargetPolicy.Classify(webServiceInterface.Metadata));
            Assert.Equal(ComXidlTargetApplicability.Applicable, ComXidlTargetPolicy.Classify(comInterface.Metadata));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void DoesNotPromoteDeclarationLikeMarkupInsideDocumentation()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                <idl>
                  <library>
                    <interface name="IReal" extends="$unknown">
                      <method name="Describe">
                        <desc>Text before <interface name="DocumentationOnly" extends="$unknown" /> text after.</desc>
                      </method>
                    </interface>
                  </library>
                </idl>
                """);

            var manifest = XidlDiscovery.Discover(path, "7.2.24");

            Assert.Equal("IReal", Assert.Single(manifest.Interfaces).Name);
            Assert.DoesNotContain(manifest.Interfaces, item => item.Name == "DocumentationOnly");
            var libraryNode = Assert.Single(manifest.Source.Children);
            var interfaceNode = Assert.Single(libraryNode.Children);
            var methodNode = Assert.Single(interfaceNode.Children);
            var descriptionNode = Assert.Single(methodNode.Children);
            var embeddedInterface = Assert.Single(descriptionNode.Children);
            Assert.Equal("desc", descriptionNode.Name);
            Assert.Equal("interface", embeddedInterface.Name);
            Assert.Equal("DocumentationOnly", embeddedInterface.Attributes["name"]);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<FileNotFoundException>(() => XidlDiscovery.Discover(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".xidl"), "test"));
    }
}

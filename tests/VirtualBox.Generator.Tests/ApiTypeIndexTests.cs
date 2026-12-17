using Xunit;
using VirtualBox.Generator.Discovery;

namespace VirtualBox.Generator.Tests;

public sealed class ApiTypeIndexTests
{
    [Fact]
    public void Build_ResolvesDeclaredTypesAndIndexesUuid()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <interface name="IThing" uuid="11111111-1111-1111-1111-111111111111">
                  <attribute name="state" type="ThingState" />
                  <method name="getPoint"><param name="value" type="Point" dir="return" /></method>
                </interface>
                <enum name="ThingState" uuid="22222222-2222-2222-2222-222222222222"><const name="Ready" value="1" /></enum>
                <struct name="Point" uuid="33333333-3333-3333-3333-333333333333"><field name="x" type="long" /></struct>
              </library>
            </idl>
            """);

        try
        {
            var manifest = XidlDiscovery.Discover(path, "7.2");
            var index = ApiTypeIndex.Build(manifest);

            Assert.Equal(3, index.ByName.Count);
            Assert.Equal(manifest.SchemaVersion, index.SchemaVersion);
            Assert.Equal(manifest.VirtualBoxVersion, index.VirtualBoxVersion);
            Assert.Contains("22222222-2222-2222-2222-222222222222", index.ByUuid.Keys);
            Assert.All(index.References.Where(x => x.TypeName is "ThingState" or "Point"), x => Assert.NotNull(x.ResolvedType));
            Assert.DoesNotContain(index.Diagnostics, x => x.Code == "XIDL104");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Build_ReportsDuplicateNamesAndUnresolvedTypes()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <interface name="IThing" uuid="11111111-1111-1111-1111-111111111111">
                  <attribute name="missing" type="INotDeclared" />
                </interface>
                <enum name="Duplicate"><const name="A" value="1" /></enum>
                <struct name="Duplicate"><field name="x" type="long" /></struct>
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL101");
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL104" && x.Message.Contains("INotDeclared", StringComparison.Ordinal));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Build_ReportsInterfaceInheritanceCycles()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <interface name="IFirst" uuid="11111111-1111-1111-1111-111111111111" extends="ISecond" />
                <interface name="ISecond" uuid="22222222-2222-2222-2222-222222222222" extends="IFirst" />
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL105" && x.Severity == "Error");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Build_ReportsDuplicateInterfaceNamesWithoutThrowing()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <interface name="IDuplicate" uuid="11111111-1111-1111-1111-111111111111" />
                <interface name="IDuplicate" uuid="22222222-2222-2222-2222-222222222222" />
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL101");
        }
        finally { File.Delete(path); }
    }

    private static string WriteXidl(string xml)
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, xml);
        return path;
    }
}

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
    public void Build_TreatsErrorInfoInheritanceMarkerAsExternalSystemBase()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <interface name="IVirtualBoxErrorInfo" uuid="11111111-1111-1111-1111-111111111111" extends="$errorinfo" />
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.DoesNotContain(index.Diagnostics, diagnostic => diagnostic.Code == "XIDL104");
            Assert.DoesNotContain(index.References, reference => reference.TypeName == "$errorinfo" && reference.SourceKind == "inheritance");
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


    [Fact]
    public void Build_IndexesTypedefsAndValidatesAliasTargets()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <typedef name="VBoxLong" type="long" />
                <typedef name="VBoxIdentifier" type="MissingType" />
                <interface name="IThing" uuid="11111111-1111-1111-1111-111111111111">
                  <attribute name="value" type="VBoxLong" />
                </interface>
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.Contains("VBoxLong", index.ByName.Keys);
            Assert.Equal("typedef", index.ByName["VBoxLong"].Kind);
            Assert.Contains(index.References, x => x.TypeName == "VBoxLong" && x.ResolvedType is not null);
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL104" && x.Message.Contains("MissingType", StringComparison.Ordinal));
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL108" && x.Severity == "Error" &&
                x.Message.Contains("MissingType", StringComparison.Ordinal));
            Assert.False(ComTypeValidationGate.Evaluate(index).IsEligible);
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL108" && x.Severity == "Error" &&
                x.Message.Contains("MissingType", StringComparison.Ordinal));
            Assert.False(ComTypeValidationGate.Evaluate(index).IsEligible);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Build_ReportsTypedefCycles()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <typedef name="FirstAlias" type="SecondAlias" />
                <typedef name="SecondAlias" type="FirstAlias" />
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL107" && x.Severity == "Error");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Build_ReportsMalformedAndDuplicateUuids()
    {
        var path = WriteXidl("""
            <idl version="7.2">
              <library name="VBox">
                <interface name="IBad" uuid="not-a-guid" />
                <enum name="First" uuid="11111111-1111-1111-1111-111111111111" />
                <struct name="Second" uuid="11111111-1111-1111-1111-111111111111" />
                <typedef name="BrokenAlias" />
              </library>
            </idl>
            """);

        try
        {
            var index = ApiTypeIndex.Build(XidlDiscovery.Discover(path, "7.2"));
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL102" && x.Severity == "Error");
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL106" && x.Severity == "Error");
            Assert.Contains(index.Diagnostics, x => x.Code == "XIDL103");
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

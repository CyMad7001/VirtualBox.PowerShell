using Xunit;
using VirtualBox.Generator.Discovery;

namespace VirtualBox.Generator.Tests;

public sealed class CoverageReportTests
{
    [Fact]
    public void ReportsMissingAndAdditionalComMembersAndNormalizesPropertyAccessors()
    {
        var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var xidlPath = Path.Combine(directory, "xidl.json");
        var comPath = Path.Combine(directory, "com.json");
        try
        {
            File.WriteAllText(xidlPath, """{"schemaVersion":"1.1","sourceFile":"VirtualBox.xidl","sourceSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","virtualBoxVersion":"7.2","generatedUtc":"2026-01-01T00:00:00Z","source":{"name":"idl","attributes":{},"children":[]},"interfaces":[{"name":"IVirtualBox","uuid":"00000000-0000-0000-0000-000000000001","attributes":[{"name":"Version","type":"wstring","getter":"get_Version"}],"methods":[{"name":"FindMachine","parameters":[]}]}],"enums":[],"structs":[],"constants":[],"diagnostics":[]}""");
            File.WriteAllText(comPath, """{"schemaVersion":"1.1","library":{"guid":"d7569351-1750-46f0-936e-bd127d5bc264","majorVersion":1,"minorVersion":3,"lcid":0,"systemKind":"Win32"},"inspectedUtc":"2026-01-01T00:00:00Z","types":[{"name":"VirtualBox","guid":"00000000-0000-0000-0000-000000000001","typeKind":"Interface","functionCount":2,"variableCount":0,"functions":[{"name":"get_Version"},{"name":"FindMachine"}],"variables":[]},{"name":"IComOnly","functions":[],"variables":[] }]}""");
            var report = CoverageReportGenerator.Generate(xidlPath, comPath);
            Assert.Equal(1, report.MatchedInterfaces);
            Assert.Single(report.Interfaces);
            Assert.Empty(report.Interfaces[0].MissingMembers);
            Assert.Empty(report.Interfaces[0].AdditionalMembers);
            Assert.Contains("IComOnly", report.ComOnlyTypes);
        }
        finally { Directory.Delete(directory, true); }
    }
}

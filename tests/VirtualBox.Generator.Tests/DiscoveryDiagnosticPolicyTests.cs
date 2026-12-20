using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class DiscoveryDiagnosticPolicyTests
{
    [Theory]
    [InlineData("Warning", false)]
    [InlineData("warning", false)]
    [InlineData("Error", true)]
    [InlineData("Fatal", true)]
    [InlineData("", true)]
    public void IsBlocking_OnlyTreatsWarningsAsNonBlocking(string severity, bool expected)
    {
        var diagnostic = new DiscoveryDiagnostic("XIDL999", severity, "Policy test.");

        Assert.Equal(expected, DiscoveryDiagnosticPolicy.IsBlocking(diagnostic));
    }

    [Fact]
    public void HasBlocking_ReturnsTrueWhenAnyDiagnosticIsBlocking()
    {
        var diagnostics = new[]
        {
            new DiscoveryDiagnostic("XIDL104", "Warning", "Informational."),
            new DiscoveryDiagnostic("XIDL999", "Fatal", "Unknown severity.")
        };

        Assert.True(DiscoveryDiagnosticPolicy.HasBlocking(diagnostics));
    }

    [Fact]
    public void HasBlocking_ReturnsFalseForWarningsOnly()
    {
        Assert.False(DiscoveryDiagnosticPolicy.HasBlocking(new[]
        {
            new DiscoveryDiagnostic("XIDL104", "Warning", "Informational.")
        }));
    }
}

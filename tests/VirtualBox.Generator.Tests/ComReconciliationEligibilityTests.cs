using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComReconciliationEligibilityTests
{
    [Fact]
    public void Evaluate_AllowsWarningsWhenAllStructuralChecksPass()
    {
        var result = ComReconciliationEligibility.Evaluate(
            true, true, true, true, new[] { true, true },
            new[] { new DiscoveryDiagnostic("XIDL104", "Warning", "Unresolved optional reference.", null) });

        Assert.True(result);
    }

    [Theory]
    [InlineData("Error")]
    [InlineData("Fatal")]
    [InlineData("")]
    [InlineData("Informational")]
    public void Evaluate_FailsClosedForEveryNonWarningSeverity(string severity)
    {
        var result = ComReconciliationEligibility.Evaluate(
            true, true, true, true, new[] { true },
            new[] { new DiscoveryDiagnostic("TEST001", severity, "Blocking diagnostic.", null) });

        Assert.False(result);
    }

    [Fact]
    public void Evaluate_RejectsIncompleteRequiredLayout()
    {
        var result = ComReconciliationEligibility.Evaluate(
            true, true, true, true, new[] { true, false }, Array.Empty<DiscoveryDiagnostic>());

        Assert.False(result);
    }

    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    public void Evaluate_RequiresEveryReconciliationStageToBeCompatible(
        bool typesEligible, bool interfacesCompatible, bool coclassesCompatible, bool methodsCompatible)
    {
        var result = ComReconciliationEligibility.Evaluate(
            typesEligible, interfacesCompatible, coclassesCompatible, methodsCompatible,
            new[] { true }, Array.Empty<DiscoveryDiagnostic>());

        Assert.False(result);
    }
}
